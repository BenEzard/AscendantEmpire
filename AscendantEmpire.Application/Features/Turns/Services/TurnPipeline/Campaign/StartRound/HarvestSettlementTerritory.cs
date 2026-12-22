using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.Domestic.Services;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;

/// <summary>
/// Places every Settlement's workers on the tiles of its territory at the start of the Round, draws food and materials off the tiles they work, and banks what
/// it draws.
/// </summary>
/// <remarks>
/// <para>
/// The territory is the tiles carrying the Settlement in <see cref="CampaignMap.OwnedBySettlementId"/>, so a camp draws from the single tile it stands on.
/// A Settlement whose construction has not finished is not harvested for at all. See "Harvest" and "Labour" in <c>docs/design/settlements.md</c>.
/// </para>
/// <para>
/// <b>Labour.</b> The workers are the Settlement's healthy people of every status, each group weighted by the productivity of the ration its holder feeds it
/// (<see cref="RationedWorkforce"/>). They fill tiles in expansion order up to each tile's labour requirement
/// (<see cref="IPlayerLabourRequirementReader"/>), and any left over append the best unnumbered tiles to the order (<see cref="SettlementWorkAllocation"/>). Each
/// tile's expansion row is written back with the status its staffing earns, and an appended tile gets a row of its own, like a player's pick.
/// </para>
/// <para>
/// <b>Territory is managed land</b> (<see cref="ManagedLand"/>): a tile gives its owner's yield, river included for food, times the share of its requirement that
/// is staffed, every Round, and nothing is written to the tile's <c>Taken</c>. An occupied tile is wild and a tile with a Battle on it is Disputed: neither takes
/// workers nor is harvested.
/// </para>
/// <para>
/// <b>Patches are a stock.</b> A renewable MapResource on a worked tile, discovered and workable by the owner (<see cref="ISettlementPatchReader"/>), gives its regrowth
/// plus the owner's strip rate for its extraction method times its ceiling, at the tile's staffed fraction (<see cref="SettlementPatchHarvestCalculator"/>). That is
/// banked with the tile's yield and taken off the patch, only once the Settlement's credit goes through.
/// </para>
/// <para>
/// Each Settlement's credit goes over on its own, so one Settlement with no bank does not stop the rest of the Game harvesting.
/// </para>
/// <para>
/// Game-scoped: the start of a Round is not inside anybody's Turn, so this runs once for every Settlement in the Game rather than for one Player's.
/// </para>
/// </remarks>
internal class HarvestSettlementTerritory(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IPlayerYieldValueReader yieldValueReader,
    IPlayerLabourRequirementReader labourRequirementReader,
    IPlayerRationReader rationReader,
    ISustenanceAssetReader sustenanceAssetReader,
    IMaterialAssetReader materialAssetReader,
    ISupplySetMembershipReader supplySetMembershipReader,
    ISightDataReader sightDataReader,
    ICampaignRiverReader campaignRiverReader,
    ISettlementPatchReader patchReader,
    IPlayerExtractionRateReader extractionRateReader,
    IAssetBankCreditService creditService,
    IAssetRoundRecorder recorder,
    ILogger<HarvestSettlementTerritory> logger) : IStartCampaignRoundProcess
{
    /// <summary>
    /// Every sustenance resource, in declaration order.
    /// </summary>
    private static readonly SustenanceResource[] _SUSTENANCE_RESOURCES = Enum.GetValues<SustenanceResource>();

    /// <summary>
    /// Every material resource, in declaration order.
    /// </summary>
    private static readonly MaterialResource[] _MATERIAL_RESOURCES = Enum.GetValues<MaterialResource>();

    public string ItemName => "Harvest Settlement Territory";

    public int ExecutionOrder => (int)StartCampaignRoundProcessOrder.HarvestSettlementTerritory;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // TODO: Rerun risk. The pipeline is not transactional, so if a later start-of-Round process fails and the Round is started again, every Settlement
        //       harvests a second time. Gathering carries the same risk; guard both once the pipeline's retry story is settled.

        await using AscendantEmpireContext db = await dbFactory.CreateDbContextAsync();

        // Scalars only. The owner is the Structure's owner, which is where a Settlement's ownership lives and what a conquest moves, and a Settlement whose
        // Structure has been removed was razed along with its territory.
        var settlements = await db.Settlements
            .WhereComplete()
            .Where(settlement => settlement.GameId == context.GameId)
            .Where(settlement => settlement.StructureInstance.RemovedOnTurnId == null)
            .Select(settlement => new
            {
                settlement.Id,
                OwnerPlayerId = settlement.StructureInstance.OwnedByPlayerId,
                OwnTileId = settlement.StructureInstance.CampaignMapTileId
            })
            .ToListAsync();

        if (settlements.Count == 0)
        {
            return string.Empty;
        }

        int[] settlementIds = [.. settlements.Select(settlement => settlement.Id)];

        Dictionary<int, int> workforceBySettlementId = await ReadWorkforcesAsync(db, settlementIds);

        // The whole territory, worked or not, since the expansion order is read against it.
        Dictionary<int, HashSet<int>> territoryIdsBySettlementId = (await db.CampaignMaps
            .Where(tile => tile.GameId == context.GameId)
            .Where(tile => tile.OwnedBySettlementId != null && settlementIds.Contains(tile.OwnedBySettlementId.Value))
            .Select(tile => new { tile.CampaignMapId, SettlementId = tile.OwnedBySettlementId!.Value })
            .ToListAsync())
            .GroupBy(tile => tile.SettlementId)
            .ToDictionary(group => group.Key, group => group.Select(tile => tile.CampaignMapId).ToHashSet());

        if (territoryIdsBySettlementId.Count == 0)
        {
            return string.Empty;
        }

        // The managed, undisputed territory: the tiles that can be worked. The coordinates come back because the rivers that enrich a tile are keyed by them rather
        // than by tile id.
        List<TerritoryTile> workableTiles = await db.CampaignMaps
            .Where(tile => tile.GameId == context.GameId)
            .Where(tile => tile.OwnedBySettlementId != null && settlementIds.Contains(tile.OwnedBySettlementId.Value))
            .Where(ManagedLand.IS_MANAGED)
            .Where(tile => db.Battles.Any(battle => battle.GameId == context.GameId && battle.ConcludedAtRoundNumber == null && battle.CampaignMapTileId == tile.CampaignMapId) == false)
            .Select(tile => new TerritoryTile(
                tile.CampaignMapId,
                tile.OwnedBySettlementId!.Value,
                tile.XCoord,
                tile.YCoord,
                tile.BiomeTypeId,
                tile.CampaignMapGeographyTypeId,
                tile.Biome.IsWater,
                tile.Geography.IsWater))
            .ToListAsync();

        // Tracked, because the harvest writes each tile's status back and appends its auto-picks.
        Dictionary<int, List<SettlementExpansionTile>> expansionRowsBySettlementId = (await db.SettlementExpansionTiles
            .Where(row => settlementIds.Contains(row.SettlementId))
            .ToListAsync())
            .GroupBy(row => row.SettlementId)
            .ToDictionary(group => group.Key, group => group.ToList());

        // Null when the Game's geometry could not be read, which is told apart from "no rivers" below: it must not be mistaken for a tile that lost one.
        IReadOnlyDictionary<Coord, TileRivers>? riversByCoord = workableTiles.Count == 0
            ? null
            : await ReadRiversAsync(db, context.GameId, [.. workableTiles.Select(tile => new Coord(tile.XCoord, tile.YCoord))]);

        // One read per owning Player, however many Settlements they hold.
        var valuesByPlayerId = new Dictionary<int, PlayerYieldValues>();
        var labourByPlayerId = new Dictionary<int, PlayerLabourRequirements>();
        var ratesByPlayerId = new Dictionary<int, PlayerExtractionRates>();
        var patchesByTileId = new Dictionary<int, IReadOnlyList<SettlementPatch>>();

        foreach (var ownedSettlements in settlements.GroupBy(settlement => settlement.OwnerPlayerId))
        {
            int playerId = ownedSettlements.Key;
            HashSet<int> ownerSettlementIds = [.. ownedSettlements.Select(settlement => settlement.Id)];

            valuesByPlayerId[playerId] = await yieldValueReader.GetValuesAsync(db, playerId);
            labourByPlayerId[playerId] = await labourRequirementReader.GetRequirementsAsync(db, playerId);
            ratesByPlayerId[playerId] = await extractionRateReader.GetRatesAsync(db, playerId);

            PatchTile[] ownerPatchTiles =
            [
                .. workableTiles
                    .Where(tile => ownerSettlementIds.Contains(tile.SettlementId))
                    .Select(tile => new PatchTile(tile.CampaignMapId, tile.BiomeTypeId, tile.GeographyTypeId))
            ];

            foreach ((int tileId, IReadOnlyList<SettlementPatch> patches) in await patchReader.GetPatchesAsync(db, context.GameId, playerId, ownerPatchTiles))
            {
                patchesByTileId[tileId] = patches;
            }
        }

        IReadOnlyDictionary<SustenanceResource, int> sustenanceAssetIds = await sustenanceAssetReader.GetAssetIdsAsync(db);
        IReadOnlyDictionary<MaterialResource, int> materialAssetIds = await materialAssetReader.GetAssetIdsAsync(db);
        IReadOnlyDictionary<int, long> rationCostByAssetId = await ReadRationCostsAsync(db, context.GameId);

        Dictionary<int, string> resourceNameByAssetId = BuildResourceNames(sustenanceAssetIds, materialAssetIds);

        Dictionary<int, List<TerritoryTile>> workableTilesBySettlementId = workableTiles
            .GroupBy(tile => tile.SettlementId)
            .ToDictionary(group => group.Key, group => group.ToList());

        int harvestedSettlementCount = 0;
        var totalTakenByAssetId = new Dictionary<int, ScaledAmount>();
        var totalUnplacedByAssetId = new Dictionary<int, ScaledAmount>();

        foreach (var settlement in settlements.OrderBy(settlement => settlement.Id))
        {
            if (territoryIdsBySettlementId.TryGetValue(settlement.Id, out HashSet<int>? territoryIds) == false)
            {
                continue;
            }

            PlayerYieldValues values = valuesByPlayerId[settlement.OwnerPlayerId];
            PlayerLabourRequirements labour = labourByPlayerId[settlement.OwnerPlayerId];
            PlayerExtractionRates rates = ratesByPlayerId[settlement.OwnerPlayerId];

            Dictionary<int, TileHarvest> fullYieldByTileId = workableTilesBySettlementId.GetValueOrDefault(settlement.Id, [])
                .ToDictionary(
                    tile => tile.CampaignMapId,
                    tile => MeasureFullYield(
                        tile,
                        labour,
                        values,
                        rates,
                        patchesByTileId.GetValueOrDefault(tile.CampaignMapId, []),
                        riversByCoord,
                        sustenanceAssetIds,
                        materialAssetIds,
                        rationCostByAssetId));

            List<SettlementExpansionTile> expansionRows = expansionRowsBySettlementId.GetValueOrDefault(settlement.Id, []);
            int workforce = workforceBySettlementId.GetValueOrDefault(settlement.Id);

            WorkAllocation allocation = AllocateWorkers(workforce, settlement.OwnTileId, territoryIds, expansionRows, fullYieldByTileId);

            WriteExpansionStatuses(db, settlement.Id, allocation, expansionRows);

            var takenByAssetId = new Dictionary<int, ScaledAmount>();
            List<PatchTake> patchTakes = [];

            foreach (StaffedTile staffed in allocation.Tiles)
            {
                if (fullYieldByTileId.TryGetValue(staffed.CampaignMapId, out TileHarvest? tileYield) == false)
                {
                    continue;
                }

                foreach ((int assetId, ScaledAmount fullYield) in tileYield.FullYieldByAssetId)
                {
                    ScaledAmount take = SettlementHarvestCalculator.CalculateTake(fullYield, staffed.Workers, staffed.Requirement);

                    if (take > ScaledAmount.Zero)
                    {
                        takenByAssetId[assetId] = takenByAssetId.GetValueOrDefault(assetId) + take;
                    }
                }

                foreach (SettlementPatch patch in tileYield.Patches)
                {
                    PatchTake? patchTake = MeasurePatchTake(patch, rates, staffed.Workers, staffed.Requirement);

                    if (patchTake is null)
                    {
                        continue;
                    }

                    patchTakes.Add(patchTake);

                    foreach ((int assetId, long amountRaw) in patchTake.AssetsRawByAssetId)
                    {
                        takenByAssetId[assetId] = takenByAssetId.GetValueOrDefault(assetId) + ScaledAmount.FromRaw(amountRaw);
                    }
                }
            }

            AssetCredit[] credits =
            [
                .. takenByAssetId
                    .Where(entry => entry.Value > ScaledAmount.Zero)
                    .OrderBy(entry => entry.Key)
                    .Select(entry => AssetCredit.AtSettlement(settlement.OwnerPlayerId, settlement.Id, entry.Key, entry.Value))
            ];

            if (credits.Length == 0)
            {
                continue;
            }

            // One call per Settlement, so a Settlement with no bank cannot take the rest of the Game's harvest down with it. Capacity still binds correctly:
            // it binds per Settlement, and a later call picks up the rows an earlier one left in the change tracker.
            ServiceResult<IReadOnlyList<AssetCreditPlacement>> creditResult = await creditService.CreditAsync(db, credits);

            if (creditResult.HasSucceeded == false)
            {
                logger.LogWarning(
                    "Settlement Id {SettlementId} in Game Id {GameId} could not bank its harvest this Round: {Errors}",
                    settlement.Id,
                    context.GameId,
                    string.Join("; ", creditResult.Errors));

                continue;
            }

            harvestedSettlementCount++;

            await ChargePatchesAsync(db, patchTakes);

            var unplacedByAssetId = new Dictionary<int, ScaledAmount>();

            foreach (AssetCreditPlacement placement in creditResult.SuccessValue ?? [])
            {
                unplacedByAssetId[placement.Credit.AssetId] = unplacedByAssetId.GetValueOrDefault(placement.Credit.AssetId) + ScaledAmount.FromRaw(placement.RawUnplaced);
            }

            foreach (AssetCredit credit in credits)
            {
                await recorder.AddProductionAsync(
                    db,
                    settlement.OwnerPlayerId,
                    context.CurrentRoundNumber,
                    settlement.Id,
                    credit.AssetId,
                    produced: credit.Amount,
                    lost: unplacedByAssetId.GetValueOrDefault(credit.AssetId));
            }

            AddInto(totalTakenByAssetId, takenByAssetId);
            AddInto(totalUnplacedByAssetId, unplacedByAssetId);

            logger.LogInformation(
                "Settlement Id {SettlementId} of Player Id {PlayerId} (workforce {Workforce}, spare {SpareWorkers}) worked {WorkedTileCount} territory tile(s), "
                    + "{AutoSelectedCount} newly picked, in Game Id {GameId}, Round {RoundNumber}: {Harvested}. Wasted for want of storage: {Wasted}.",
                settlement.Id,
                settlement.OwnerPlayerId,
                workforce,
                allocation.SpareWorkers,
                allocation.Tiles.Count(tile => tile.Workers > 0),
                allocation.Tiles.Count(tile => tile.IsAutoSelected),
                context.GameId,
                context.CurrentRoundNumber,
                DescribeAmounts(takenByAssetId, resourceNameByAssetId),
                DescribeAmounts(unplacedByAssetId, resourceNameByAssetId));
        }

        await db.SaveChangesAsync();

        logger.LogInformation(
            "Harvested {SettlementCount} Settlement(s) across {TileCount} workable territory tile(s) in Game Id {GameId} at the start of Round {RoundNumber}: "
                + "{Harvested}. Wasted for want of storage: {Wasted}.",
            harvestedSettlementCount,
            workableTiles.Count,
            context.GameId,
            context.CurrentRoundNumber,
            DescribeAmounts(totalTakenByAssetId, resourceNameByAssetId),
            DescribeAmounts(totalUnplacedByAssetId, resourceNameByAssetId));

        return string.Empty;
    }

    /// <summary>
    /// Each Settlement's workers: the healthy people of every status, each group weighted by the productivity of the ration its holder feeds it.
    /// </summary>
    /// <remarks>
    /// The holder is the bank's Player rather than the Structure's owner, since a ration belongs to whoever holds the people. A Settlement with nobody in it is
    /// absent.
    /// </remarks>
    private async Task<Dictionary<int, int>> ReadWorkforcesAsync(AscendantEmpireContext db, int[] settlementIds)
    {
        var groups = await db.PopulationSegments
            .Where(segment => segment.AssetBank.SettlementId != null && settlementIds.Contains(segment.AssetBank.SettlementId.Value))
            .Where(segment => segment.HealthyCount > 0)
            .Select(segment => new
            {
                SettlementId = segment.AssetBank.SettlementId!.Value,
                HolderPlayerId = segment.AssetBank.PlayerId,
                segment.AssetId,
                segment.NationalityPlayerId,
                segment.HealthyCount
            })
            .ToListAsync();

        IReadOnlyDictionary<int, PlayerRations> rationsByPlayerId = await rationReader.GetRationsAsync(db, [.. groups.Select(group => group.HolderPlayerId).Distinct()]);

        return groups
            .GroupBy(group => group.SettlementId)
            .ToDictionary(
                settlement => settlement.Key,
                settlement => RationedWorkforce.Calculate(settlement.Select(group =>
                    (group.HealthyCount, rationsByPlayerId[group.HolderPlayerId].For(group.AssetId, group.NationalityPlayerId)))));
    }

    /// <summary>
    /// Places one Settlement's workers: along its expansion order as it reads against the territory, then on the best unnumbered workable tiles.
    /// </summary>
    private static WorkAllocation AllocateWorkers(
        int workforce,
        int ownTileId,
        HashSet<int> territoryIds,
        List<SettlementExpansionTile> expansionRows,
        Dictionary<int, TileHarvest> fullYieldByTileId)
    {
        ExpansionTileRow[] stored = [.. expansionRows.Select(row => new ExpansionTileRow(row.CampaignMapId, row.ExpansionOrder, row.Status))];

        IReadOnlyList<ExpansionTileRow> order = ExpansionOrderRules.Read(ownTileId, stored, territoryIds);

        // A tile that cannot be worked keeps its place but needs nobody, so its requirement is never read.
        LabourTile[] labourTiles =
        [
            .. order.Select(row => fullYieldByTileId.TryGetValue(row.CampaignMapId, out TileHarvest? tile)
                ? new LabourTile(row.CampaignMapId, tile.Requirement, IsWorkable: true)
                : new LabourTile(row.CampaignMapId, LabourRequirementCalculator.MINIMUM_REQUIREMENT, IsWorkable: false))
        ];

        HashSet<int> orderedIds = [.. order.Select(row => row.CampaignMapId)];

        IReadOnlyList<CandidateTile> candidates = SettlementWorkAllocation.RankCandidates(fullYieldByTileId
            .Where(entry => orderedIds.Contains(entry.Key) == false)
            .Select(entry => new CandidateTile(entry.Key, entry.Value.Requirement, entry.Value.FoodRations, entry.Value.Materials)));

        return SettlementWorkAllocation.Allocate(workforce, labourTiles, candidates);
    }

    /// <summary>
    /// Writes each staffed tile's status onto its expansion row, adding the row where there is none: the own tile of a Settlement completed before the order
    /// existed, or a tile the allocator appended.
    /// </summary>
    /// <remarks>
    /// Rows are never renumbered here: an appended tile goes after the highest number stored, and the read closes up any gap a lost tile left.
    /// </remarks>
    private static void WriteExpansionStatuses(AscendantEmpireContext db, int settlementId, WorkAllocation allocation, List<SettlementExpansionTile> expansionRows)
    {
        Dictionary<int, SettlementExpansionTile> rowByTileId = expansionRows.ToDictionary(row => row.CampaignMapId);
        int nextOrder = expansionRows.Count == 0 ? 2 : Math.Max(2, expansionRows.Max(row => row.ExpansionOrder) + 1);

        for (int index = 0; index < allocation.Tiles.Count; index++)
        {
            StaffedTile staffed = allocation.Tiles[index];

            if (rowByTileId.TryGetValue(staffed.CampaignMapId, out SettlementExpansionTile? row))
            {
                row.Status = staffed.Status;

                continue;
            }

            // The read always puts the own tile first.
            int expansionOrder = index == 0 && staffed.IsAutoSelected == false ? 1 : nextOrder++;

            var added = new SettlementExpansionTile
            {
                SettlementId = settlementId,
                CampaignMapId = staffed.CampaignMapId,
                ExpansionOrder = expansionOrder,
                Status = staffed.Status
            };

            db.SettlementExpansionTiles.Add(added);
            expansionRows.Add(added);
        }
    }

    /// <summary>
    /// What one workable tile gives its owner when fully worked, its patches included, and the workers that takes.
    /// </summary>
    /// <remarks>
    /// A patch's take joins the scores auto-selection ranks by, but not <see cref="TileHarvest.FullYieldByAssetId"/>: a patch is a stock rather than a rate, so its
    /// take is measured again against the tile's actual staffing (<see cref="MeasurePatchTake"/>). Patch food the people do not eat counts as materials.
    /// </remarks>
    private static TileHarvest MeasureFullYield(
        TerritoryTile tile,
        PlayerLabourRequirements labour,
        PlayerYieldValues values,
        PlayerExtractionRates rates,
        IReadOnlyList<SettlementPatch> patches,
        IReadOnlyDictionary<Coord, TileRivers>? riversByCoord,
        IReadOnlyDictionary<SustenanceResource, int> sustenanceAssetIds,
        IReadOnlyDictionary<MaterialResource, int> materialAssetIds,
        IReadOnlyDictionary<int, long> rationCostByAssetId)
    {
        bool isWater = CampaignTileTerrain.IsWater(tile.BiomeIsWater, tile.GeographyIsWater);
        TileRivers? rivers = riversByCoord?.GetValueOrDefault(new Coord(tile.XCoord, tile.YCoord));

        var fullYieldByAssetId = new Dictionary<int, ScaledAmount>();
        ScaledAmount foodRations = ScaledAmount.Zero;
        ScaledAmount materials = ScaledAmount.Zero;

        foreach (SustenanceResource resource in _SUSTENANCE_RESOURCES)
        {
            // A missing Asset is a seeding fault, which SustenanceAssetReader documents.
            if (sustenanceAssetIds.TryGetValue(resource, out int assetId) == false)
            {
                continue;
            }

            ScaledAmount? yieldValue = RiverSustenanceBonus.Apply(values.GetValue(tile.BiomeTypeId, resource), resource, rivers, isWater);

            if (yieldValue is null || yieldValue.Value <= ScaledAmount.Zero)
            {
                continue;
            }

            fullYieldByAssetId[assetId] = yieldValue.Value;

            // Food the people do not eat, such as fodder, is banked but does not make a tile worth picking for food.
            if (rationCostByAssetId.TryGetValue(assetId, out long amountPerUnit))
            {
                foodRations += new CarriedRation(assetId, yieldValue.Value.RawValue, amountPerUnit).InRations;
            }
        }

        // There is no river bonus, since a river adds only food.
        foreach (MaterialResource resource in _MATERIAL_RESOURCES)
        {
            // A missing Asset is a seeding fault, which IMaterialAssetReader documents.
            if (materialAssetIds.TryGetValue(resource, out int assetId) == false)
            {
                continue;
            }

            ScaledAmount? yieldValue = values.GetValue(tile.BiomeTypeId, resource);

            if (yieldValue is null || yieldValue.Value <= ScaledAmount.Zero)
            {
                continue;
            }

            fullYieldByAssetId[assetId] = yieldValue.Value;
            materials += yieldValue.Value;
        }

        int requirement = labour.GetRequirement(tile.BiomeTypeId);

        foreach (SettlementPatch patch in patches)
        {
            PatchTake? fullyStaffed = MeasurePatchTake(patch, rates, requirement, requirement);

            foreach ((int assetId, long amountRaw) in fullyStaffed?.AssetsRawByAssetId ?? new Dictionary<int, long>())
            {
                if (rationCostByAssetId.TryGetValue(assetId, out long amountPerUnit))
                {
                    foodRations += new CarriedRation(assetId, amountRaw, amountPerUnit).InRations;
                }
                else
                {
                    materials += ScaledAmount.FromRaw(amountRaw);
                }
            }
        }

        return new TileHarvest(requirement, fullYieldByAssetId, foodRations, materials, patches);
    }

    /// <summary>
    /// What one patch gives at the tile's staffing in strip mode, and what that costs it, or <see langword="null"/> when it gives nothing.
    /// </summary>
    /// <remarks>
    /// A single-quantity patch is charged the whole take whatever its switches leave on, since the yields switched off are extracted and lost. A Distribution is
    /// charged only the whole units its split gives, so what the floors drop stays on the tile.
    /// </remarks>
    private static PatchTake? MeasurePatchTake(SettlementPatch patch, PlayerExtractionRates rates, long workers, int requirement)
    {
        // TODO: The take mode is a Settlement setting, with a Player-wide default, that a later ticket adds. Every Settlement strips until then.
        ScaledPercent? stripRate = rates.GetStripRate(patch.ExtractionMethod);

        if (stripRate is null)
        {
            return null;
        }

        long takeRaw = SettlementPatchHarvestCalculator.CalculateTakeRaw(
            patch.QuantityRaw,
            patch.MaximumQuantityRaw,
            patch.GrowthPercentage,
            stripRate.Value,
            workers,
            requirement,
            PatchTakeMode.Strip);

        if (takeRaw <= 0)
        {
            return null;
        }

        if (patch.IsDistribution)
        {
            IReadOnlyDictionary<int, long> split = SettlementPatchHarvestCalculator.SplitDistributionTake(patch.Amounts, takeRaw);

            return split.Count == 0 ? null : new PatchTake(patch, split, split.Values.Sum());
        }

        Dictionary<int, long> assetsRaw = patch.Yields
            .Select(yield => (yield.AssetId, AmountRaw: TakeResourcesRules.CalculateAssetAmountRaw(takeRaw, yield.AmountPerUnit)))
            .Where(entry => entry.AmountRaw > 0)
            .ToDictionary(entry => entry.AssetId, entry => entry.AmountRaw);

        return new PatchTake(patch, assetsRaw, takeRaw);
    }

    /// <summary>
    /// Takes what a Settlement harvested off the patches it worked.
    /// </summary>
    /// <remarks>
    /// Floored at 0 against the row as it stands, so a patch charged twice in one Round cannot go negative. A patch run to 0 is left for regeneration to class as
    /// dormant at the end of the Round.
    /// </remarks>
    private static async Task ChargePatchesAsync(AscendantEmpireContext db, IReadOnlyList<PatchTake> patchTakes)
    {
        if (patchTakes.Count == 0)
        {
            return;
        }

        int[] instanceIds = [.. patchTakes.Select(take => take.Patch.MapResourceInstanceId).Distinct()];
        int[] distributionIds = [.. patchTakes.Where(take => take.Patch.IsDistribution).Select(take => take.Patch.MapResourceInstanceId).Distinct()];

        Dictionary<int, MapResourceInstance> instanceById = await db.MapResourceInstances
            .Where(instance => instanceIds.Contains(instance.Id))
            .ToDictionaryAsync(instance => instance.Id);

        Dictionary<(int InstanceId, int AssetId), MapResourceInstanceAmount> amountByKey = distributionIds.Length == 0
            ? new Dictionary<(int InstanceId, int AssetId), MapResourceInstanceAmount>()
            : await db.MapResourceInstanceAmounts
                .Where(amount => distributionIds.Contains(amount.MapResourceInstanceId))
                .ToDictionaryAsync(amount => (amount.MapResourceInstanceId, amount.AssetId));

        foreach (PatchTake take in patchTakes)
        {
            if (take.Patch.IsDistribution)
            {
                foreach ((int assetId, long amountRaw) in take.AssetsRawByAssetId)
                {
                    if (amountByKey.TryGetValue((take.Patch.MapResourceInstanceId, assetId), out MapResourceInstanceAmount? amount))
                    {
                        amount.Amount = Math.Max(0, amount.Amount - amountRaw);
                    }
                }

                continue;
            }

            if (instanceById.TryGetValue(take.Patch.MapResourceInstanceId, out MapResourceInstance? instance) && instance.Quantity is long quantity)
            {
                instance.Quantity = Math.Max(0, quantity - take.ChargeRaw);
            }
        }
    }

    /// <summary>
    /// What one ration of the people's Food set costs in each of its Assets, or nothing where the diet is not seeded.
    /// </summary>
    /// <remarks>
    /// Only auto-selection reads this, to rank tiles by food. Without it every tile scores no food and the ranking falls to materials, which is worth a warning
    /// but not a reason to stop the harvest.
    /// </remarks>
    private async Task<IReadOnlyDictionary<int, long>> ReadRationCostsAsync(AscendantEmpireContext db, int gameId)
    {
        SettlementDiet? diet = await SettlementDiet.ReadAsync(db);

        if (diet is null)
        {
            logger.LogWarning(
                "The people's Food set was not found while harvesting Settlement territory in Game Id {GameId}, so no tile was ranked by its food when picking new tiles.",
                gameId);

            return new Dictionary<int, long>();
        }

        IReadOnlyDictionary<int, IReadOnlyDictionary<int, long>> amountsPerUnitBySetId = await supplySetMembershipReader.GetAmountsPerUnitAsync(db, [diet.SupplySetId]);

        return amountsPerUnitBySetId.GetValueOrDefault(diet.SupplySetId) ?? new Dictionary<int, long>();
    }

    /// <summary>
    /// The resource each harvested Asset stands for, so a log line can name what was taken rather than an Asset id.
    /// </summary>
    private static Dictionary<int, string> BuildResourceNames(
        IReadOnlyDictionary<SustenanceResource, int> sustenanceAssetIds,
        IReadOnlyDictionary<MaterialResource, int> materialAssetIds)
    {
        var names = new Dictionary<int, string>();

        foreach ((SustenanceResource resource, int assetId) in sustenanceAssetIds)
        {
            names[assetId] = resource.ToString();
        }

        foreach ((MaterialResource resource, int assetId) in materialAssetIds)
        {
            names[assetId] = resource.ToString();
        }

        return names;
    }

    /// <summary>
    /// Amounts in whole units by resource, such as <c>Forage 12.5, Wood 30</c>, or <c>nothing</c> where every amount is zero.
    /// </summary>
    private static string DescribeAmounts(Dictionary<int, ScaledAmount> amountsByAssetId, Dictionary<int, string> resourceNameByAssetId)
    {
        string[] parts =
        [
            .. amountsByAssetId
                .Where(entry => entry.Value > ScaledAmount.Zero)
                .OrderBy(entry => entry.Key)
                .Select(entry => $"{resourceNameByAssetId.GetValueOrDefault(entry.Key, $"Asset {entry.Key}")} {entry.Value}")
        ];

        return parts.Length == 0 ? "nothing" : string.Join(", ", parts);
    }

    private static void AddInto(Dictionary<int, ScaledAmount> totals, Dictionary<int, ScaledAmount> amounts)
    {
        foreach ((int assetId, ScaledAmount amount) in amounts)
        {
            totals[assetId] = totals.GetValueOrDefault(assetId) + amount;
        }
    }

    /// <summary>
    /// The river edges of the territory tiles, keyed by coordinate, or <see langword="null"/> when they could not be read.
    /// </summary>
    /// <remarks>
    /// A Game whose geometry cannot be read is a data defect, but refusing here would stop the Round from starting. The Settlements harvest off their biomes
    /// alone instead, which is what every tile offered before rivers enriched them.
    /// </remarks>
    private async Task<IReadOnlyDictionary<Coord, TileRivers>?> ReadRiversAsync(AscendantEmpireContext db, int gameId, IReadOnlyCollection<Coord> coords)
    {
        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(db, gameId);

        if (geometry is null)
        {
            logger.LogWarning("Game Id {GameId}'s map geometry was not found while harvesting Settlement territory, so no river yield was counted on any tile.", gameId);

            return null;
        }

        return await campaignRiverReader.GetTileRiversAsync(db, gameId, coords, geometry);
    }

    /// <summary>
    /// One tile of one Settlement's territory: where it is and what it is.
    /// </summary>
    /// <remarks>
    /// No yields ride along: they are the owning Player's rather than the biome's, and are read once per Player.
    /// </remarks>
    private sealed record TerritoryTile(
        int CampaignMapId,
        int SettlementId,
        int XCoord,
        int YCoord,
        BiomeType BiomeTypeId,
        CampaignMapGeographyType GeographyTypeId,
        bool BiomeIsWater,
        bool GeographyIsWater);

    /// <summary>
    /// One workable tile fully worked: the workers it takes, its owner's full yield of each Asset, the scores auto-selection ranks it by, and the patches on it.
    /// </summary>
    private sealed record TileHarvest(
        int Requirement,
        IReadOnlyDictionary<int, ScaledAmount> FullYieldByAssetId,
        ScaledAmount FoodRations,
        ScaledAmount Materials,
        IReadOnlyList<SettlementPatch> Patches);

    /// <summary>
    /// What one patch gave a Settlement this Round, raw by Asset, and what it costs the patch: units of it, or for a Distribution the sum of its Assets taken.
    /// </summary>
    private sealed record PatchTake(SettlementPatch Patch, IReadOnlyDictionary<int, long> AssetsRawByAssetId, long ChargeRaw);
}
