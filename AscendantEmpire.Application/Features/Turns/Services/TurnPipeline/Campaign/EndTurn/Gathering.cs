using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.Domestic.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Technologies.Classes;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndTurn;

/// <summary>
/// Feeds each of the Player's Forces from the campaign map tile it ends the Turn on and then from what it is carrying, spending what they eat off the tile's
/// biome, off any patch standing on it, and out of their own loads.
/// </summary>
/// <remarks>
/// <para>
/// What a Force needs comes from its design: the body's food <c>SupplySet</c> and the quantity of it one individual costs, compiled onto the template, times
/// the ration the Player feeds their Forces (<see cref="RationEffects"/>). What
/// the tile offers is everything whose Asset that set holds - its biome's own Forage, Hunt and Fish, and the MapResource patches on it - with each Asset
/// priced by the set, so a tile of berries feeds fewer individuals than a tile of game. The sources are built by <see cref="TileFoodSources"/>, split by
/// <see cref="FoodExtractionCalculator"/> and spent by <see cref="IFoodConsumptionService"/>; any shortfall is spread across the tile's Forces by
/// <see cref="ShortfallAllocator"/> and handed to <see cref="IUnderfedForceResolver"/>. See "What a tile stores: the amount taken" in
/// <c>docs/design/campaign-map/tile-yield.md</c>.
/// </para>
/// <para>
/// <b>The tile is stripped before a load is touched.</b> Only a Force still wanting rations once the tile has given everything it has eats what it is
/// carrying, through <see cref="ICarriedFoodConsumptionService"/>, and only what is left after that is a shortfall anyone starves for. The order is the point
/// of it: a Force marches on the country it stands in and keeps its own stores for the country that has nothing.
/// </para>
/// <para>
/// <b>Every Force feeds the same way: the banks within its reach, then the tile unless a Settlement harvests it, then its own load.</b> Only its own Settlement
/// territory puts a bank in reach - the Settlement's own and then its network, through <see cref="ICarriedFoodConsumptionService.ConsumeFromSettlementsAsync"/> -
/// and that same territory is the tile it must not eat, the Settlement already harvesting it into the bank just drawn on. Everywhere else a Force reaches no bank
/// and eats from the tile. Own land outside Settlement territory is still managed (<see cref="ManagedLand"/>), so what is taken there is cleared at Round end. A
/// Force on another Player's managed land feeds as on wild land - an interim gap until occupation is written.
/// </para>
/// <para>
/// Forces on one tile are fed by food set, cheapest set id first. They share a tile rather than a ration, so a group feeding after another sees what the
/// first one took. Today only one Food set is seeded, so the grouping only ever has one group in it.
/// </para>
/// <para>
/// A tile fed on is marked with <see cref="CampaignMapDepletion.FedOnRound"/> whether or not there was anything left to take: the marker records presence, not food.
/// </para>
/// <para>
/// Forage taken from a tile earns the Player <c>Extraction.Foraging</c> experience. Banks, loads, patches, Hunt and Fish earn none, so neither does a Force on its
/// own Settlement territory. See <c>docs/design/experience-points.md</c>.
/// </para>
/// <para>
/// Forces in a Battle do not feed. That also delivers "only one side feeds from a tile": opposing Forces can only share a tile by being in a Battle on it.
/// </para>
/// </remarks>
internal class Gathering(
    IPlayerYieldValueReader yieldValueReader,
    ISustenanceAssetReader sustenanceAssetReader,
    ISupplySetMembershipReader supplySetMembershipReader,
    IPlayerRationReader rationReader,
    ITileFoodStockReader tileFoodStockReader,
    IFoodConsumptionService foodConsumptionService,
    ICarriedFoodConsumptionService carriedFoodConsumptionService,
    IUnderfedForceResolver underfedForceResolver,
    ISightDataReader sightDataReader,
    ICampaignRiverReader campaignRiverReader,
    IExperienceAllocator experienceAllocator,
    ILogger<Gathering> logger) : IEndCampaignTurnProcess
{
    /// <summary>
    /// How much Forage the Player's Forces take between them for each point of foraging experience.
    /// </summary>
    internal const int FORAGE_PER_EXPERIENCE_POINT = 10;

    public string ItemName => "Gathering";

    public int ExecutionOrder => (int)EndCampaignTurnProcessOrder.Gathering;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        // TODO: Passing through a tile should draw 20% of a Force's need from it, and mark it fed on (FedOnRound) as well. The tiles passed through in the Turn
        //       are in units.MovementHistory; the draw needs its own ordering rules against the end-of-Turn feed.
        // TODO: UNIT_HARVEST_CAP - a maximum a Force can harvest from a tile regardless of availability (and pillaging to exceed it). See docs/design/campaign-map/tile-yield.md.
        // TODO: A mounted body burns a Fuel set (fodder) per movement point, which nothing spends yet. Its food need is already compiled and fed here.
        // TODO: Force gathering bonuses (a forager attached to a Command) should reduce what a Force draws from the tile.
        // TODO: A Force on another Player's managed tile feeds as on wild land, and what it takes is cleared at Round end. Waits on occupation being written.
        // TODO: A hidden Force feeding here raises the tile's shared Taken, which lowers what every watching Player sees (toolbar values, support level, Turns forecast) and so
        //       signals it is there. Going hungry must not give it away either. Waits on hiding and detection being modelled - see CM-45.

        if (context.PlayerId is null)
        {
            // The end of a Turn is always Player-scoped. A null here is a defect in the caller, and feeding every Player's Forces in the Game would be a great deal
            // worse than refusing.
            string error = $"{ItemName} was given an end-of-Turn context with no Player Id for Game Id {context.GameId}.";
            logger.LogError("{Error}", error);

            return error;
        }

        int playerId = context.PlayerId.Value;

        AscendantEmpireContext db = context.SharedDbContext;

        // Scalars only: nothing here needs the Force entity, and materialising it would drag the compiled template along for no reason. The appetite comes
        // off that template, which is projected through rather than loaded.
        //
        // Wiped-out Forces have no one to feed. Forces in a Battle are fighting rather than foraging, and are the only way two sides can share a tile.
        var forces = await db.UnitInstances
            .Where(u => u.GameId == context.GameId)
            .Where(u => u.PlayerId == playerId)
            .Where(u => u.HealthyCount + u.InjuredCount > 0)
            .Where(u => u.BattleId == null)
            .Select(u => new
            {
                u.Id,
                u.CampaignMapTileId,
                Individuals = (long)(u.HealthyCount + u.InjuredCount),
                FoodSupplySetId = u.UnitTemplate.Compiled!.FoodSupplySetId,
                FoodQuantity = u.UnitTemplate.Compiled!.FoodQuantity
            })
            .ToListAsync();

        Ration forceRation = (await rationReader.GetRationsAsync(db, [playerId]))[playerId].ForceRation;

        // A design that states no food need eats nothing, which is not the same as eating nothing because the tile is bare.
        var feedingForces = forces
            .Where(f => f.FoodSupplySetId is not null && f.FoodQuantity is > 0)
            .Select(f => new FeedingForce(
                f.Id,
                f.CampaignMapTileId,
                f.FoodSupplySetId!.Value,
                RationEffects.ScaleMeal(ScaledAmount.FromRaw(f.Individuals * f.FoodQuantity!.Value), forceRation)))
            .ToList();

        if (feedingForces.Count == 0)
        {
            return string.Empty;
        }

        int[] tileIds = [.. feedingForces.Select(f => f.CampaignMapTileId).Distinct()];

        // What the tile offers depends on whether it is water, which the biome and geography decide between them. The coordinates come back too, because
        // the rivers that enrich a tile are keyed by them rather than by the tile's id.
        var tiles = await db.CampaignMaps
            .Where(t => tileIds.Contains(t.CampaignMapId))
            .Select(t => new
            {
                t.CampaignMapId,
                t.XCoord,
                t.YCoord,
                t.BiomeTypeId,
                BiomeIsWater = t.Biome.IsWater,
                GeographyIsWater = t.Geography.IsWater,
                t.OwnedByPlayerId,
                t.OccupiedByPlayerId,
                t.OwnedBySettlementId
            })
            .ToDictionaryAsync(t => t.CampaignMapId);

        // The rivers on the tiles being fed from, in one call. A river raises a bank's Hunt and puts Fish on it, so it is part of what the Forces eat from.
        IReadOnlyDictionary<Coord, TileRivers> riversByCoord = await ReadRiversAsync(db, context.GameId, tiles.Values.Select(t => new Coord(t.XCoord, t.YCoord)).ToList());

        // Tracked, because these rows are about to be written. A tile never fed on has no row yet, and is given one below.
        Dictionary<int, CampaignMapDepletion> depletionByTileId = await db.CampaignMapDepletions
            .Where(d => tileIds.Contains(d.CampaignMapId))
            .ToDictionaryAsync(d => d.CampaignMapId);

        // Read through this context, so the values are the Player's as of this pipeline run.
        PlayerYieldValues values = await yieldValueReader.GetValuesAsync(db, playerId);

        // The three lookups the sources are built from, each read once for the whole feed.
        IReadOnlyDictionary<SustenanceResource, int> sustenanceAssetIds = await sustenanceAssetReader.GetAssetIdsAsync(db);

        IReadOnlyDictionary<int, IReadOnlyDictionary<int, long>> membershipsBySetId = await supplySetMembershipReader.GetAmountsPerUnitAsync(
            db,
            [.. feedingForces.Select(f => f.FoodSupplySetId).Distinct()]);

        IReadOnlyDictionary<int, IReadOnlyCollection<TileMapResourceStock>> stocksByTileId = await tileFoodStockReader.GetStocksAsync(
            db,
            context.GameId,
            playerId,
            tileIds);

        // The Settlement whose territory each tile is to this Player, which sets both the banks a Force there can reach and whether the tile is already harvested.
        Dictionary<int, int?> territorySettlementByTileId = tiles.ToDictionary(
            pair => pair.Key,
            pair => ManagedLand.SettlementTerritoryOf(playerId, pair.Value.OwnedByPlayerId, pair.Value.OccupiedByPlayerId, pair.Value.OwnedBySettlementId));

        // Every Force eats from the banks within its reach before any tile is touched, so a tile eats only what the banks could not cover.
        TerritoryFoodDraw[] territoryDraws =
        [
            .. feedingForces
                .Where(force => territorySettlementByTileId.GetValueOrDefault(force.CampaignMapTileId) is not null)
                .Select(force => new TerritoryFoodDraw(force.UnitInstanceId, force.FoodSupplySetId, force.Need, territorySettlementByTileId[force.CampaignMapTileId]!.Value))
        ];

        IReadOnlyDictionary<int, ScaledAmount> fedFromBanks = await carriedFoodConsumptionService.ConsumeFromSettlementsAsync(
            db,
            playerId: playerId,
            roundNumber: context.CurrentRoundNumber,
            territoryDraws,
            membershipsBySetId);

        ScaledAmount totalFromBanks = fedFromBanks.Values.Aggregate(ScaledAmount.Zero, (sum, fed) => sum + fed);

        var results = new List<ForceFeedingResult>();
        var consumptions = new List<TileFoodConsumption>();
        ScaledAmount totalFed = totalFromBanks;
        ScaledAmount totalShortfall = ScaledAmount.Zero;
        ScaledAmount totalForageTaken = ScaledAmount.Zero;

        foreach (var forcesOnTile in feedingForces.GroupBy(f => f.CampaignMapTileId).OrderBy(g => g.Key))
        {
            int tileId = forcesOnTile.Key;

            if (tiles.TryGetValue(tileId, out var tile) == false)
            {
                // A Force pointing at a tile that does not exist is a data defect, but failing here would leave the Player unable to end their Turn at all.
                logger.LogWarning(
                    "Campaign map tile Id {CampaignMapTileId} was not found while feeding Player Id {PlayerId}'s Forces in Game Id {GameId}, so the Forces on it did not feed.",
                    tileId,
                    playerId,
                    context.GameId);

                continue;
            }

            bool isHarvestedBySettlement = territorySettlementByTileId[tileId] is not null;
            bool isBankFedInFull = forcesOnTile.All(force => Remaining(force, fedFromBanks) == ScaledAmount.Zero);

            if (isHarvestedBySettlement || isBankFedInFull)
            {
                // Settlement territory is already harvested into the bank just drawn on, so the tile is left alone; so is a tile nobody still needs to eat from.
                foreach (FeedingForce force in forcesOnTile.OrderBy(f => f.UnitInstanceId))
                {
                    ScaledAmount shortfall = Remaining(force, fedFromBanks);

                    results.Add(new ForceFeedingResult(force.UnitInstanceId, tileId, force.Need, force.Need - shortfall, shortfall));
                    totalShortfall += shortfall;
                }

                continue;
            }

            if (depletionByTileId.TryGetValue(tileId, out CampaignMapDepletion? depletion) == false)
            {
                depletion = new CampaignMapDepletion { CampaignMapId = tileId, GameId = context.GameId };
                db.CampaignMapDepletions.Add(depletion);
                depletionByTileId.Add(tileId, depletion);
            }

            // What the tile's patches hold, drawn down as each food set's group eats from them.
            IReadOnlyCollection<TileMapResourceStock> stocks = stocksByTileId.GetValueOrDefault(tileId, []);
            var takenOnTile = new Dictionary<FoodSourceKey, ScaledAmount>();

            foreach (var group in forcesOnTile.GroupBy(f => f.FoodSupplySetId).OrderBy(g => g.Key))
            {
                IReadOnlyDictionary<int, long> amountPerUnitByAssetId = membershipsBySetId.GetValueOrDefault(group.Key, new Dictionary<int, long>());

                IReadOnlyCollection<FoodSource> sources = TileFoodSources.GetAvailable(
                    CampaignTileTerrain.IsWater(tile.BiomeIsWater, tile.GeographyIsWater),
                    values,
                    tile.BiomeTypeId,
                    depletion,
                    sustenanceAssetIds,
                    amountPerUnitByAssetId,
                    RemainingStocks(stocks, takenOnTile),
                    riversByCoord.GetValueOrDefault(new Coord(tile.XCoord, tile.YCoord)));

                // What is left of each Force's need once the banks have fed it, which on wild land is the whole of it.
                Dictionary<int, long> needByForceId = group.ToDictionary(f => f.UnitInstanceId, f => Remaining(f, fedFromBanks).RawValue);
                ScaledAmount need = group.Aggregate(ScaledAmount.Zero, (sum, force) => sum + Remaining(force, fedFromBanks));

                FoodExtraction extraction = FoodExtractionCalculator.Extract(need, sources);

                foreach ((FoodSourceKey key, ScaledAmount taken) in extraction.Taken)
                {
                    takenOnTile[key] = takenOnTile.GetValueOrDefault(key) + taken;

                    if (key.Resource == SustenanceResource.Forage)
                    {
                        totalForageTaken += taken;
                    }
                }

                // A tile's shortfall falls on its Forces in proportion to what each of them needed, which is their individuals where their designs agree.
                Dictionary<int, ScaledAmount> shortfallByForceId = ShortfallAllocator.Allocate(extraction.Shortfall, needByForceId);

                foreach (FeedingForce force in group.OrderBy(f => f.UnitInstanceId))
                {
                    ScaledAmount forceShortfall = shortfallByForceId[force.UnitInstanceId];

                    results.Add(new ForceFeedingResult(force.UnitInstanceId, tileId, force.Need, force.Need - forceShortfall, forceShortfall));
                }

                totalFed += extraction.NeedMet;
                totalShortfall += extraction.Shortfall;
            }

            // Set whether or not anything was taken: the marker records that Forces were here.
            depletion.FedOnRound = context.CurrentRoundNumber;

            consumptions.Add(new TileFoodConsumption(depletion, takenOnTile));
        }

        // Spent before saving, so the tile's loss and the consequences of going hungry land in the same save.
        await foodConsumptionService.ConsumeAsync(db, context.GameId, consumptions);

        await AccrueForagingExperienceAsync(db, context, playerId, totalForageTaken);

        // Only once the tile or the banks have given what they can does a Force eat its own load, which is its last meal before it starts to starve.
        Dictionary<int, int> foodSetIdByForceId = feedingForces.ToDictionary(force => force.UnitInstanceId, force => force.FoodSupplySetId);

        IReadOnlyDictionary<int, ScaledAmount> fedFromCargo = await carriedFoodConsumptionService.ConsumeAsync(
            db,
            playerId,
            [
                .. results
                    .Where(result => result.IsUnderfed)
                    .Select(result => new CarriedFoodDraw(result.UnitInstanceId, foodSetIdByForceId[result.UnitInstanceId], result.Shortfall))
            ],
            membershipsBySetId);

        ScaledAmount totalFromCargo = ScaledAmount.Zero;

        if (fedFromCargo.Count > 0)
        {
            results = [.. results.Select(result => WithFed(result, fedFromCargo))];

            totalFromCargo = fedFromCargo.Values.Aggregate(ScaledAmount.Zero, (sum, fed) => sum + fed);
            totalFed += totalFromCargo;
            totalShortfall -= totalFromCargo;
        }

        // The Round is part of how each Force's casualty roll is derived, and the Turn is what a destroyed Force's history row is stamped with.
        await underfedForceResolver.ResolveAsync(
            db,
            gameId: context.GameId,
            playerId: playerId,
            roundNumber: context.CurrentRoundNumber,
            playerTurnId: context.PlayerTurnId,
            results: results);

        await db.SaveChangesAsync();

        logger.LogInformation(
            "Fed {ForceCount} Force(s) belonging to Player Id {PlayerId} in Game Id {GameId}, Round {RoundNumber}, across {TileCount} tile(s): {TotalFed} ration(s) eaten, "
                + "{TotalFromBanks} of them out of Settlement banks, {TotalFromCargo} out of their own loads, {TotalShortfall} short.",
            results.Count,
            playerId,
            context.GameId,
            context.CurrentRoundNumber,
            tileIds.Length,
            totalFed.ToDecimal(),
            totalFromBanks.ToDecimal(),
            totalFromCargo.ToDecimal(),
            totalShortfall.ToDecimal());

        return string.Empty;
    }

    /// <summary>
    /// Stages the foraging experience the Player's Forces earned by living off the land this Turn.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Takes the Turn's whole Forage, so it is rounded down once rather than once per Force. Nothing is saved here: the accrual commits in the caller's save, with
    /// the depletion that earned it.
    /// </para>
    /// <para>
    /// A refused accrual is logged rather than failing the Turn. It means the experience catalogue is not seeded, and that must not stop a Player's Forces eating.
    /// </para>
    /// </remarks>
    private async Task AccrueForagingExperienceAsync(AscendantEmpireContext db, TurnPipelineContextData context, int playerId, ScaledAmount forageTaken)
    {
        int points = checked((int)(forageTaken.ToWholeRoundedDown() / FORAGE_PER_EXPERIENCE_POINT));

        if (points == 0)
        {
            return;
        }

        ServiceResultBase accrual = await experienceAllocator.AccrueAsync(
            db,
            context.GameId,
            playerId,
            new Dictionary<string, int> { [ExperienceTypeCodes.EXTRACTION_FORAGING] = points },
            CancellationToken.None);

        if (accrual.HasSucceeded == false)
        {
            logger.LogWarning(
                "{Points} point(s) of foraging experience earned by Player Id {PlayerId} in Game Id {GameId} during Round {RoundNumber} were refused: {Errors}",
                points,
                playerId,
                context.GameId,
                context.CurrentRoundNumber,
                string.Join("; ", accrual.Errors));
        }
    }

    /// <summary>
    /// What each patch on the tile has left after the groups that have already eaten.
    /// </summary>
    private static IReadOnlyCollection<TileMapResourceStock> RemainingStocks(
        IReadOnlyCollection<TileMapResourceStock> stocks,
        IReadOnlyDictionary<FoodSourceKey, ScaledAmount> takenOnTile)
    {
        if (takenOnTile.Count == 0)
        {
            return stocks;
        }

        return
        [
            .. stocks.Select(stock =>
            {
                if (stock.Available is null)
                {
                    return stock;
                }

                var key = new FoodSourceKey(FoodSourceType.MapResource, Resource: null, stock.MapResourceInstanceId, stock.AssetId);
                ScaledAmount taken = takenOnTile.GetValueOrDefault(key);

                return stock with { Available = stock.Available.Value > taken ? stock.Available.Value - taken : ScaledAmount.Zero };
            })
        ];
    }

    /// <summary>
    /// The river edges of the tiles being fed from, keyed by coordinate.
    /// </summary>
    /// <remarks>
    /// A Game whose geometry cannot be read is a data defect, but refusing here would leave the Player unable to end their Turn. The Forces feed from the biome alone
    /// instead, which is what every tile offered before rivers enriched them.
    /// </remarks>
    private async Task<IReadOnlyDictionary<Coord, TileRivers>> ReadRiversAsync(AscendantEmpireContext db, int gameId, IReadOnlyCollection<Coord> coords)
    {
        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(db, gameId);

        if (geometry is null)
        {
            logger.LogWarning("Game Id {GameId}'s map geometry was not found while feeding Forces, so no river food was counted on any tile.", gameId);

            return new Dictionary<Coord, TileRivers>();
        }

        return await campaignRiverReader.GetTileRiversAsync(db, gameId, coords, geometry);
    }

    /// <summary>
    /// What is left of a Force's need once the Settlement banks have fed it.
    /// </summary>
    private static ScaledAmount Remaining(FeedingForce force, IReadOnlyDictionary<int, ScaledAmount> fedFromBanks)
    {
        return force.Need - fedFromBanks.GetValueOrDefault(force.UnitInstanceId);
    }

    /// <summary>
    /// The result a Force ends the feed with, once what it ate out of its own load is counted against its shortfall.
    /// </summary>
    /// <remarks>
    /// A Force whose shortfall was covered in full is no longer underfed, and so takes no casualties at all.
    /// </remarks>
    private static ForceFeedingResult WithFed(ForceFeedingResult result, IReadOnlyDictionary<int, ScaledAmount> fedByForceId)
    {
        if (fedByForceId.TryGetValue(result.UnitInstanceId, out ScaledAmount fed) == false)
        {
            return result;
        }

        return result with { Fed = result.Fed + fed, Shortfall = result.Shortfall - fed };
    }

    /// <summary>
    /// One Force about to eat: where it stands, what set it eats from, and how many rations it needs this Turn.
    /// </summary>
    private sealed record FeedingForce(int UnitInstanceId, int CampaignMapTileId, int FoodSupplySetId, ScaledAmount Need);
}
