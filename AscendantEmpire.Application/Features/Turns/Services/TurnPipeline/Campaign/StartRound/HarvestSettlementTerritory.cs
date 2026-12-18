using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;

/// <summary>
/// Draws every Settlement's food and materials off the tiles of its own territory at the start of the Round, and banks what it draws.
/// </summary>
/// <remarks>
/// <para>
/// The territory is the tiles carrying the Settlement in <see cref="CampaignMap.OwnedBySettlementId"/>, so a camp draws from the single tile it stands on.
/// A Settlement whose construction has not finished is not harvested for at all. See "Harvest" in <c>docs/design/settlements.md</c>.
/// </para>
/// <para>
/// <b>Territory is managed land</b> (<see cref="ManagedLand"/>): every resource is taken at <c>MIN(owner's yield, civilians × CIVILIAN_HARVEST_RATE)</c>, every
/// Round, and nothing is written to the tile's <c>Taken</c>. The yield is the biome's base with the owner's yield modifiers, plus the river for food. An occupied
/// tile is wild and a tile with a Battle on it is Disputed, and neither is harvested.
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
    ISustenanceAssetReader sustenanceAssetReader,
    IMaterialAssetReader materialAssetReader,
    ISightDataReader sightDataReader,
    ICampaignRiverReader campaignRiverReader,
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

        // TODO: The MapResources standing on a territory tile are not harvested. A patch of berries or timber on owned ground is taken by a Force through
        //       TakeResources and by nothing else - see "Not part of this model" in docs/design/settlements.md.
        // TODO RS-67: Nothing is shown to the Player yet. What a Settlement gathered, and what was wasted for want of storage, is recorded but not read.
        // TODO: Nothing consumes the harvest. A Settlement's people are meant to eat out of the bank at the end of the Round, and the surplus is meant to
        //       fund growth.
        // TODO: Civilians work every tile at once, which a population cannot do. An allocation - a count per Settlement and tile - replaces
        //       SettlementWorkAllocation and nothing else.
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
                // Every status works the fields; only the healthy count.
                Workforce = db.PopulationSegments.Where(segment => segment.AssetBank.SettlementId == settlement.Id).Sum(segment => segment.HealthyCount),
                OwnerPlayerId = settlement.StructureInstance.OwnedByPlayerId
            })
            .ToListAsync();

        if (settlements.Count == 0)
        {
            return string.Empty;
        }

        int[] settlementIds = [.. settlements.Select(settlement => settlement.Id)];

        // The managed, undisputed territory. The coordinates come back because the rivers that enrich a tile are keyed by them rather than by tile id.
        List<TerritoryTile> tiles = await db.CampaignMaps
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
                tile.Biome.IsWater,
                tile.Geography.IsWater))
            .ToListAsync();

        if (tiles.Count == 0)
        {
            return string.Empty;
        }

        // Null when the Game's geometry could not be read, which is told apart from "no rivers" below: it must not be mistaken for a tile that lost one.
        IReadOnlyDictionary<Coord, TileRivers>? riversByCoord = await ReadRiversAsync(db, context.GameId, [.. tiles.Select(tile => new Coord(tile.XCoord, tile.YCoord))]);

        // One read per owning Player, however many Settlements they hold.
        var valuesByPlayerId = new Dictionary<int, PlayerYieldValues>();

        foreach (int playerId in settlements.Select(settlement => settlement.OwnerPlayerId).Distinct())
        {
            valuesByPlayerId[playerId] = await yieldValueReader.GetValuesAsync(db, playerId);
        }

        IReadOnlyDictionary<SustenanceResource, int> sustenanceAssetIds = await sustenanceAssetReader.GetAssetIdsAsync(db);
        IReadOnlyDictionary<MaterialResource, int> materialAssetIds = await materialAssetReader.GetAssetIdsAsync(db);

        Dictionary<int, string> resourceNameByAssetId = BuildResourceNames(sustenanceAssetIds, materialAssetIds);

        Dictionary<int, List<TerritoryTile>> tilesBySettlementId = tiles
            .GroupBy(tile => tile.SettlementId)
            .ToDictionary(group => group.Key, group => group.OrderBy(tile => tile.CampaignMapId).ToList());

        int harvestedSettlementCount = 0;
        var totalTakenByAssetId = new Dictionary<int, ScaledAmount>();
        var totalUnplacedByAssetId = new Dictionary<int, ScaledAmount>();

        foreach (var settlement in settlements.OrderBy(settlement => settlement.Id))
        {
            if (tilesBySettlementId.TryGetValue(settlement.Id, out List<TerritoryTile>? territory) == false)
            {
                // No managed territory: unfinished, or every tile occupied or disputed.
                continue;
            }

            long civilians = SettlementWorkAllocation.CiviliansOnTile(settlement.Workforce);
            PlayerYieldValues values = valuesByPlayerId[settlement.OwnerPlayerId];

            var takenByAssetId = new Dictionary<int, ScaledAmount>();

            foreach (TerritoryTile tile in territory)
            {
                bool isWater = CampaignTileTerrain.IsWater(tile.BiomeIsWater, tile.GeographyIsWater);
                TileRivers? rivers = riversByCoord?.GetValueOrDefault(new Coord(tile.XCoord, tile.YCoord));

                HarvestSustenance(tile, isWater, rivers, civilians, values, sustenanceAssetIds, takenByAssetId);
                HarvestMaterials(tile, civilians, values, materialAssetIds, takenByAssetId);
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
                "Settlement Id {SettlementId} of Player Id {PlayerId} (workforce {Workforce}) harvested from {TileCount} territory tile(s) in Game Id {GameId}, Round {RoundNumber}: "
                    + "{Harvested}. Wasted for want of storage: {Wasted}.",
                settlement.Id,
                settlement.OwnerPlayerId,
                settlement.Workforce,
                territory.Count,
                context.GameId,
                context.CurrentRoundNumber,
                DescribeAmounts(takenByAssetId, resourceNameByAssetId),
                DescribeAmounts(unplacedByAssetId, resourceNameByAssetId));
        }

        await db.SaveChangesAsync();

        logger.LogInformation(
            "Harvested {SettlementCount} Settlement(s) across {TileCount} territory tile(s) in Game Id {GameId} at the start of Round {RoundNumber}: "
                + "{Harvested}. Wasted for want of storage: {Wasted}.",
            harvestedSettlementCount,
            tiles.Count,
            context.GameId,
            context.CurrentRoundNumber,
            DescribeAmounts(totalTakenByAssetId, resourceNameByAssetId),
            DescribeAmounts(totalUnplacedByAssetId, resourceNameByAssetId));

        return string.Empty;
    }

    /// <summary>
    /// Takes one tile's sustenance for a Settlement, accumulating what is banked.
    /// </summary>
    private static void HarvestSustenance(
        TerritoryTile tile,
        bool isWater,
        TileRivers? rivers,
        long civilians,
        PlayerYieldValues values,
        IReadOnlyDictionary<SustenanceResource, int> sustenanceAssetIds,
        Dictionary<int, ScaledAmount> takenByAssetId)
    {
        foreach (SustenanceResource resource in _SUSTENANCE_RESOURCES)
        {
            if (sustenanceAssetIds.TryGetValue(resource, out int assetId) == false)
            {
                // A seeding fault, which SustenanceAssetReader documents.
                continue;
            }

            ScaledAmount? yieldValue = RiverSustenanceBonus.Apply(values.GetValue(tile.BiomeTypeId, resource), resource, rivers, isWater);
            ScaledAmount take = SettlementHarvestCalculator.CalculateTake(yieldValue, civilians);

            if (take <= ScaledAmount.Zero)
            {
                continue;
            }

            takenByAssetId[assetId] = takenByAssetId.GetValueOrDefault(assetId) + take;
        }
    }

    /// <summary>
    /// Takes one tile's materials for a Settlement, accumulating what is banked.
    /// </summary>
    /// <remarks>
    /// There is no river bonus, since a river adds only food.
    /// </remarks>
    private static void HarvestMaterials(
        TerritoryTile tile,
        long civilians,
        PlayerYieldValues values,
        IReadOnlyDictionary<MaterialResource, int> materialAssetIds,
        Dictionary<int, ScaledAmount> takenByAssetId)
    {
        foreach (MaterialResource resource in _MATERIAL_RESOURCES)
        {
            if (materialAssetIds.TryGetValue(resource, out int assetId) == false)
            {
                // A seeding fault, which IMaterialAssetReader documents.
                continue;
            }

            ScaledAmount take = SettlementHarvestCalculator.CalculateTake(values.GetValue(tile.BiomeTypeId, resource), civilians);

            if (take <= ScaledAmount.Zero)
            {
                continue;
            }

            takenByAssetId[assetId] = takenByAssetId.GetValueOrDefault(assetId) + take;
        }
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
        bool BiomeIsWater,
        bool GeographyIsWater);
}
