using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.Domestic.Services;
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
using AscendantEmpire.Domain.Enums.Settlements;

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
/// (<see cref="RationedWorkforce"/>). They fill the player's tiles in order up to each tile's labour requirement
/// (<see cref="IPlayerLabourRequirementReader"/>), and any left over go to the best of the other tiles (<see cref="SettlementWorkAllocation"/>), picked again every
/// Round. Each tile's expansion row is written back with the status its staffing earns, and the picks replace the last Round's Auto rows. Excluded tiles are never worked.
/// </para>
/// <para>
/// <b>Territory is managed land</b> (<see cref="ManagedLand"/>): a tile gives its owner's yield, river included for food, times the share of its requirement that
/// is staffed, every Round, and nothing is written to the tile's <c>Taken</c>. An occupied tile is wild and a tile with a Battle on it is Disputed: neither takes
/// workers nor is harvested.
/// </para>
/// <para>
/// <b>Patches are a stock.</b> A renewable MapResource on a worked tile, discovered and workable by the owner (<see cref="ISettlementPatchReader"/>), gives its regrowth
/// plus the owner's strip rate for its extraction method times what it held when first worked, at the tile's staffed fraction
/// (<see cref="SettlementPatchHarvestCalculator"/>). That is banked with the tile's yield and taken off the patch, only once the Settlement's credit goes through.
/// The owner's technologies can add a bonus to what is banked, rolled each Round (<see cref="PatchYieldBonusRules"/>) and never taken off the patch.
/// </para>
/// <para>
/// Each Settlement's credit goes over on its own, so one Settlement with no bank does not stop the rest of the Game harvesting.
/// </para>
/// <para>
/// Game-scoped: the start of a Round is not inside anybody's Turn, so this runs once for every Settlement in the Game rather than for one Player's.
/// </para>
/// </remarks>
internal class HarvestSettlementTerritory(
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
    public string ItemName => "Harvest Settlement Territory";

    public int ExecutionOrder => (int)StartCampaignRoundProcessOrder.HarvestSettlementTerritory;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        ArgumentNullException.ThrowIfNull(context);

        AscendantEmpireContext db = context.SharedDbContext;

        // The row is tracked for its spare workers. The owner is the Structure's owner, which is where a Settlement's ownership lives and what a conquest moves, and
        // a Settlement whose Structure has been removed was razed along with its territory.
        var settlements = await db.Settlements
            .WhereComplete()
            .Where(settlement => settlement.GameId == context.GameId)
            .Where(settlement => settlement.StructureInstance.RemovedOnTurnId == null)
            .Select(settlement => new
            {
                settlement.Id,
                Entity = settlement,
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

        // Tracked, because the harvest writes each tile's status back and replaces its auto-picks.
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

        long? gameSeed = patchesByTileId.Values.Any(patches => patches.Any(patch => patch.MaximumYieldBonus.RawValue > 0))
            ? await ReadGameSeedAsync(db, context.GameId)
            : null;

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

            var values = new SettlementHarvestValues(
                valuesByPlayerId[settlement.OwnerPlayerId],
                labourByPlayerId[settlement.OwnerPlayerId],
                ratesByPlayerId[settlement.OwnerPlayerId],
                sustenanceAssetIds,
                materialAssetIds,
                rationCostByAssetId);

            Dictionary<int, SettlementTileHarvest> harvestByTileId = workableTilesBySettlementId.GetValueOrDefault(settlement.Id, [])
                .ToDictionary(
                    tile => tile.CampaignMapId,
                    tile => SettlementTileHarvestCalculator.MeasureFullYield(
                        tile.BiomeTypeId,
                        CampaignTileTerrain.IsWater(tile.BiomeIsWater, tile.GeographyIsWater),
                        riversByCoord?.GetValueOrDefault(new Coord(tile.XCoord, tile.YCoord)),
                        patchesByTileId.GetValueOrDefault(tile.CampaignMapId, []),
                        values));

            List<SettlementExpansionTile> expansionRows = expansionRowsBySettlementId.GetValueOrDefault(settlement.Id, []);
            int workforce = workforceBySettlementId.GetValueOrDefault(settlement.Id);

            WorkAllocation allocation = SettlementTileHarvestCalculator.AllocateWorkers(
                workforce,
                settlement.OwnTileId,
                territoryIds,
                [.. expansionRows.Select(row => new ExpansionTileRow(row.CampaignMapId, row.ExpansionOrder, row.Status, row.Selection))],
                harvestByTileId);

            WriteExpansionRows(db, settlement.Id, allocation, expansionRows);
            settlement.Entity.SpareWorkers = allocation.SpareWorkers;

            (IReadOnlyDictionary<int, ScaledAmount> takenByAssetId, IReadOnlyList<SettlementPatchTake> patchTakes) =
                SettlementTileHarvestCalculator.MeasureTake(
                    allocation,
                    harvestByTileId,
                    values.Rates,
                    mapResourceTypeId => gameSeed is long seed
                        ? PatchYieldBonusRules.RollShare(seed, context.CurrentRoundNumber, settlement.OwnerPlayerId, mapResourceTypeId)
                        : 0);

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
                    + "{AutoSelectedCount} auto-picked, in Game Id {GameId}, Round {RoundNumber}: {Harvested}. Wasted for want of storage: {Wasted}.",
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
    /// The Game's seed, or <see langword="null"/> when the Game was not found, in which case no yield bonus is given.
    /// </summary>
    private async Task<long?> ReadGameSeedAsync(AscendantEmpireContext db, int gameId)
    {
        long? gameSeed = await db.GameIndex
            .Where(game => game.Id == gameId)
            .Select(game => (long?)game.GenerationSeed)
            .SingleOrDefaultAsync();

        if (gameSeed is null)
        {
            logger.LogError("Game Id {GameId} was not found, so its Settlements' harvests got no yield bonus.", gameId);
        }

        return gameSeed;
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
    /// Writes each staffed tile's status onto its expansion row and replaces the Auto rows with this Round's picks. The own tile of a Settlement completed before the
    /// order existed gets its row here.
    /// </summary>
    /// <remarks>
    /// Rows are never renumbered, which could collide on the unique order index. Every Auto row is deleted and each pick inserted after the highest number the player's
    /// tiles hold; EF deletes before it inserts, so a pick can reuse a tile or a number within the one save. The read closes up any gap a lost tile left.
    /// </remarks>
    private static void WriteExpansionRows(AscendantEmpireContext db, int settlementId, WorkAllocation allocation, List<SettlementExpansionTile> expansionRows)
    {
        db.SettlementExpansionTiles.RemoveRange(expansionRows.Where(row => row.Selection == SettlementTileSelection.Auto));

        Dictionary<int, SettlementExpansionTile> rowByTileId = expansionRows
            .Where(row => row.Selection != SettlementTileSelection.Auto)
            .ToDictionary(row => row.CampaignMapId);

        int nextOrder = Math.Max(1, rowByTileId.Values.Max(row => row.ExpansionOrder) ?? 1) + 1;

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

            db.SettlementExpansionTiles.Add(new SettlementExpansionTile
            {
                SettlementId = settlementId,
                CampaignMapId = staffed.CampaignMapId,
                ExpansionOrder = expansionOrder,
                Status = staffed.Status,
                Selection = staffed.IsAutoSelected ? SettlementTileSelection.Auto : SettlementTileSelection.Player
            });
        }
    }

    /// <summary>
    /// Takes what a Settlement harvested off the patches it worked, and records what each held where this is the first time it has been worked.
    /// </summary>
    /// <remarks>
    /// Floored at 0 against the row as it stands, so a patch charged twice in one Round cannot go negative. A patch run to 0 is left for regeneration to class as
    /// dormant at the end of the Round.
    /// </remarks>
    private static async Task ChargePatchesAsync(AscendantEmpireContext db, IReadOnlyList<SettlementPatchTake> patchTakes)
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

        foreach (SettlementPatchTake take in patchTakes)
        {
            MapResourceInstance? instance = instanceById.GetValueOrDefault(take.Patch.MapResourceInstanceId);

            if (instance is not null)
            {
                instance.FirstWorkedQuantity ??= take.Patch.FirstWorkedQuantityRaw;
            }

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

            if (instance?.Quantity is long quantity)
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
    private static string DescribeAmounts(IReadOnlyDictionary<int, ScaledAmount> amountsByAssetId, Dictionary<int, string> resourceNameByAssetId)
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

    private static void AddInto(Dictionary<int, ScaledAmount> totals, IReadOnlyDictionary<int, ScaledAmount> amounts)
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
}
