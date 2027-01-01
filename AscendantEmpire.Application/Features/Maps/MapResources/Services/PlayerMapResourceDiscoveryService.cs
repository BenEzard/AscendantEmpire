using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Settlements;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Services;

/// <inheritdoc cref="IPlayerMapResourceDiscoveryService"/>
/// <remarks>
/// Logs nothing about what is or is not found, since a log is one more place an undiscovered deposit could show.
/// </remarks>
internal sealed class PlayerMapResourceDiscoveryService(ISightDataReader sightDataReader) : IPlayerMapResourceDiscoveryService
{
    /// <summary>
    /// What the draw is keyed on for an instance that has no layers.
    /// </summary>
    private const int _NO_LAYER = 0;

    /// <inheritdoc/>
    public async Task DiscoverForRoundAsync(
        AscendantEmpireContext context,
        int gameId,
        int roundNumber,
        IReadOnlyCollection<ObserverFieldOfView> views,
        CancellationToken cancelToken = default)
    {
        SearchGround? ground = await ReadGroundAsync(context, gameId, roundNumber, cancelToken);

        if (ground is null)
        {
            return;
        }

        ILookup<int, ObserverFieldOfView> viewsByPlayer = views.ToLookup(view => view.Observer.PlayerId);
        int[] playerIds = [.. viewsByPlayer.Select(group => group.Key).Union(ground.WorkedTiles.Select(tile => tile.PlayerId)).Order()];

        foreach (int playerId in playerIds)
        {
            ObserverFieldOfView[] ownViews = [.. viewsByPlayer[playerId]];
            HashSet<int> reach = [.. TilesIn(ownViews), .. ground.WorkedTiles.Where(tile => tile.PlayerId == playerId).Select(tile => tile.CampaignMapId)];

            // The digest reads the Round that just closed, so this is what shows it on the Turn that follows.
            await DiscoverAsync(context, ground, playerId, ownViews, reach, announcedRoundNumber: roundNumber - 1, cancelToken);
        }
    }

    /// <inheritdoc/>
    public async Task DiscoverOnStepAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        int roundNumber,
        IReadOnlyCollection<int> movedUnitIds,
        IReadOnlyCollection<ObserverFieldOfView> views,
        CancellationToken cancelToken = default)
    {
        ObserverFieldOfView[] ownViews = [.. views.Where(view => view.Observer.PlayerId == playerId)];
        HashSet<int> reach = [.. TilesIn(ownViews.Where(view => view.Observer.RecordType == RecordType.Unit && movedUnitIds.Contains(view.Observer.Id)))];

        if (reach.Count == 0)
        {
            return;
        }

        SearchGround? ground = await ReadGroundAsync(context, gameId, roundNumber, cancelToken);

        if (ground is not null)
        {
            await DiscoverAsync(context, ground, playerId, ownViews, reach, announcedRoundNumber: roundNumber, cancelToken);
        }
    }

    private static IEnumerable<int> TilesIn(IEnumerable<ObserverFieldOfView> views)
    {
        return views.SelectMany(view => view.SeenTiles).Select(tile => tile.CampaignMapId);
    }

    private static async Task DiscoverAsync(
        AscendantEmpireContext context,
        SearchGround ground,
        int playerId,
        IReadOnlyCollection<ObserverFieldOfView> ownViews,
        IReadOnlyCollection<int> reach,
        int announcedRoundNumber,
        CancellationToken cancelToken)
    {
        MapResourceAvailability availability = await MapResourceAvailability.ReadAsync(context, ground.GameId, playerId, cancelToken);

        List<Candidate> candidates = await ReadCandidatesAsync(context, ground.GameId, reach, [.. availability.UnavailableTypeIds], cancelToken);

        if (candidates.Count == 0)
        {
            return;
        }

        int[] instanceIds = [.. candidates.Select(candidate => candidate.InstanceId)];

        Dictionary<int, PlayerKnownMapResource> knownByInstance = await context.PlayerKnownMapResources
            .Where(known => known.GameId == ground.GameId && known.PlayerId == playerId && instanceIds.Contains(known.MapResourceInstanceId))
            .ToDictionaryAsync(known => known.MapResourceInstanceId, cancelToken);

        ILookup<int, LayerRow> layersByInstance = await ReadLayersAsync(context, [.. candidates.Where(candidate => candidate.IsStratified).Select(candidate => candidate.InstanceId)], cancelToken);

        ILookup<int, SightObserver> observersByTile = ownViews
            .SelectMany(view => view.SeenTiles, (view, tile) => (tile.CampaignMapId, view.Observer))
            .ToLookup(pair => pair.CampaignMapId, pair => pair.Observer);

        List<LikelihoodModifier> modifiers = await context.PlayerMapResourceModifiers
            .Where(modifier => modifier.GameId == ground.GameId && modifier.PlayerId == playerId && modifier.Target == MapResourceModifierTarget.DiscoveryLikelihood)
            .Select(modifier => new LikelihoodModifier(modifier.MapResourceTypeId, modifier.MapResourceCategoryId, modifier.FlatValue, modifier.PercentValue))
            .ToListAsync(cancelToken);

        List<Candidate> finds = [];

        foreach (Candidate candidate in candidates)
        {
            PlayerKnownMapResource? known = knownByInstance.GetValueOrDefault(candidate.InstanceId);
            LayerRow[] layers = [.. layersByInstance[candidate.InstanceId]];

            int? layerNumber = candidate.IsStratified
                ? MapResourceDiscoveryRules.LayerToObserve(
                    [.. layers.Select(layer => new DiscoverableLayer(layer.LayerNumber, layer.Quantity > 0, availability.IsLayerLocked(candidate.TypeId, layer.LayerNumber)))],
                    known?.DeepestLayerSurveyed ?? 0)
                : known is null ? _NO_LAYER : null;

            if (layerNumber is null || IsFound(candidate, layerNumber.Value) == false)
            {
                continue;
            }

            if (known is null)
            {
                known = new PlayerKnownMapResource { GameId = ground.GameId, PlayerId = playerId, MapResourceInstanceId = candidate.InstanceId, DiscoveredOnRound = ground.RoundNumber };
                context.PlayerKnownMapResources.Add(known);
            }

            known.DeepestLayerSurveyed = candidate.IsStratified ? layerNumber : null;
            finds.Add(candidate);

            bool IsFound(Candidate deposit, int layer)
            {
                // A buried layer is never obvious, whatever its type's surface is.
                if (deposit.IsFoundOnSight && layer <= 1)
                {
                    return true;
                }

                decimal baseLikelihood = layer <= 1
                    ? deposit.DiscoveryLikelihood
                    : layers.Single(row => row.LayerNumber == layer).DiscoveryLikelihood ?? 0;

                LikelihoodModifier[] applied = [.. modifiers.Where(modifier => modifier.TypeId == deposit.TypeId || modifier.CategoryId == deposit.CategoryId)];

                double likelihood = MapResourceDiscoveryRules.ModifyLikelihood(
                    baseLikelihood,
                    flatValue: applied.Sum(modifier => modifier.FlatValue),
                    percentValue: applied.Sum(modifier => modifier.PercentValue));

                double rolls = CountRolls(ground, playerId, deposit.CampaignMapId, observersByTile[deposit.CampaignMapId]);

                return MapResourceDiscoveryRules.IsDiscovered(ground.GameSeed, deposit.InstanceId, playerId, ground.RoundNumber, layer, likelihood, rolls);
            }
        }

        IReadOnlySet<int> firstSeenTypeIds = await RecordFirstSightsAsync(context, ground, playerId, [.. finds.Select(find => find.TypeId).Distinct()], cancelToken);
        await RememberAsync(context, ground.GameId, playerId, finds, cancelToken);

        Candidate[] news = [.. finds.Where(find => find.IsFoundOnSight == false || firstSeenTypeIds.Contains(find.TypeId))];
        await AnnounceAsync(context, ground.GameId, playerId, announcedRoundNumber, news, cancelToken);
    }

    /// <remarks>
    /// Units on a Settlement tile are left out, because the Settlement already searches through the tiles it works.
    /// </remarks>
    private static double CountRolls(SearchGround ground, int playerId, int campaignMapId, IEnumerable<SightObserver> observers)
    {
        Coord location = ground.Geometry.GetCoord(campaignMapId);

        DiscoveryWatcher[] watchers = [.. observers
            .Where(observer => observer.RecordType == RecordType.Structure || ground.SettlementLocations.Contains(observer.Location) == false)
            .Select(observer => new DiscoveryWatcher(
                observer.RecordType == RecordType.Structure ? null : observer.HealthyTroops ?? 0,
                observer.Detection,
                ground.Geometry.GetDistance(observer.Location, location)))];

        return MapResourceDiscoveryRules.CountRolls(watchers, ground.WorkedTiles.Count(tile => tile.PlayerId == playerId && tile.CampaignMapId == campaignMapId));
    }

    /// <summary>
    /// The instances in reach that hold something, of a type open to the Player, whether or not they already know them.
    /// </summary>
    /// <remarks>
    /// Exhausted means what it does to <c>GetPlayerMapResourcesHandler</c>, so nothing is found that the map would then not show. Query syntax because an instance has
    /// no navigation to its type.
    /// </remarks>
    private static async Task<List<Candidate>> ReadCandidatesAsync(
        AscendantEmpireContext context,
        int gameId,
        IReadOnlyCollection<int> reach,
        IReadOnlyCollection<int> unavailableTypeIds,
        CancellationToken cancelToken)
    {
        return await (
            from instance in context.MapResourceInstances
            join type in context.MapResourceTypes on instance.MapResourceTypeId equals type.Id
            where instance.GameId == gameId
                && reach.Contains(instance.CampaignMapId)
                && unavailableTypeIds.Contains(type.Id) == false
                && (instance.Quantity == null || instance.Quantity > 0)
                && (type.IsDistribution == false
                    || context.MapResourceInstanceAmounts.Any(amount => amount.MapResourceInstanceId == instance.Id && amount.Amount > 0))
            orderby instance.Id
            select new Candidate(instance.Id, instance.CampaignMapId, instance.Slot, type.Id, type.MapResourceCategoryId, type.IsStratified, type.IsFoundOnSight, type.DiscoveryLikelihood))
            .ToListAsync(cancelToken);
    }

    private static async Task<ILookup<int, LayerRow>> ReadLayersAsync(AscendantEmpireContext context, IReadOnlyCollection<int> instanceIds, CancellationToken cancelToken)
    {
        if (instanceIds.Count == 0)
        {
            return Enumerable.Empty<LayerRow>().ToLookup(layer => layer.InstanceId);
        }

        List<LayerRow> layers = await (
            from layer in context.MapResourceInstanceLayers
            join instance in context.MapResourceInstances on layer.MapResourceInstanceId equals instance.Id
            join typeLayer in context.MapResourceTypeLayers
                on new { instance.MapResourceTypeId, layer.LayerNumber } equals new { typeLayer.MapResourceTypeId, typeLayer.LayerNumber }
            where instanceIds.Contains(instance.Id)
            select new LayerRow(instance.Id, layer.LayerNumber, layer.Quantity, typeLayer.DiscoveryLikelihood))
            .ToListAsync(cancelToken);

        return layers.ToLookup(layer => layer.InstanceId);
    }

    /// <returns>The types the Player had never seen before.</returns>
    private static async Task<IReadOnlySet<int>> RecordFirstSightsAsync(AscendantEmpireContext context, SearchGround ground, int playerId, IReadOnlyCollection<int> typeIds, CancellationToken cancelToken)
    {
        HashSet<int> firstSeenTypeIds = [];

        if (typeIds.Count == 0)
        {
            return firstSeenTypeIds;
        }

        Dictionary<int, PlayerMapResourceTypeKnowledge> knowledgeByType = await context.PlayerMapResourceTypeKnowledge
            .Where(knowledge => knowledge.GameId == ground.GameId && knowledge.PlayerId == playerId && typeIds.Contains(knowledge.MapResourceTypeId))
            .ToDictionaryAsync(knowledge => knowledge.MapResourceTypeId, cancelToken);

        foreach (int typeId in typeIds)
        {
            if (knowledgeByType.TryGetValue(typeId, out PlayerMapResourceTypeKnowledge? knowledge) == false)
            {
                knowledge = new PlayerMapResourceTypeKnowledge { GameId = ground.GameId, PlayerId = playerId, MapResourceTypeId = typeId };
                context.PlayerMapResourceTypeKnowledge.Add(knowledge);
            }

            if (knowledge.FirstSeenOnRound is null)
            {
                knowledge.FirstSeenOnRound = ground.RoundNumber;
                firstSeenTypeIds.Add(typeId);
            }
        }

        return firstSeenTypeIds;
    }

    /// <summary>
    /// Tells the Player of the finds, once per type and tile.
    /// </summary>
    /// <remarks>
    /// A deposit can be found twice within one digest, when its surveyed layers are worked out in between, so what the digest already holds is left out.
    /// </remarks>
    private static async Task AnnounceAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        int announcedRoundNumber,
        IReadOnlyCollection<Candidate> finds,
        CancellationToken cancelToken)
    {
        if (finds.Count == 0)
        {
            return;
        }

        var announced = await context.PlayerNotifications
            .Where(row => row.GameId == gameId && row.PlayerId == playerId && row.RoundNumber == announcedRoundNumber && row.NotificationType == PlayerNotificationType.MapResourceFound)
            .Select(row => new { row.SubjectId, row.CampaignMapTileId })
            .ToListAsync(cancelToken);

        HashSet<(int? TypeId, int? TileId)> announcedPlaces = [.. announced.Select(row => (row.SubjectId, row.CampaignMapTileId))];

        foreach (Candidate find in finds)
        {
            if (announcedPlaces.Add((find.TypeId, find.CampaignMapId)) == false)
            {
                continue;
            }

            context.PlayerNotifications.Add(new PlayerNotification
            {
                GameId = gameId,
                PlayerId = playerId,
                RoundNumber = announcedRoundNumber,
                NotificationType = PlayerNotificationType.MapResourceFound,
                SubjectType = PlayerNotificationSubjectType.MapResourceType,
                SubjectId = find.TypeId,
                CampaignMapTileId = find.CampaignMapId
            });
        }
    }

    /// <summary>
    /// Puts the finds on the Player's map.
    /// </summary>
    /// <remarks>
    /// Not left to the next read of the map, which remembers only what is in sight by then: the Observer may have moved on, and a find is never made twice.
    /// </remarks>
    private static async Task RememberAsync(AscendantEmpireContext context, int gameId, int playerId, IReadOnlyCollection<Candidate> finds, CancellationToken cancelToken)
    {
        if (finds.Count == 0)
        {
            return;
        }

        int[] tileIds = [.. finds.Select(find => find.CampaignMapId).Distinct()];

        Dictionary<(int CampaignMapId, byte Slot), PlayerSeenMapResource> seenByPlace = await context.PlayerSeenMapResources
            .Where(seen => seen.GameId == gameId && seen.PlayerId == playerId && tileIds.Contains(seen.CampaignMapId))
            .ToDictionaryAsync(seen => (seen.CampaignMapId, seen.Slot), cancelToken);

        foreach (Candidate find in finds)
        {
            if (seenByPlace.TryGetValue((find.CampaignMapId, find.Slot), out PlayerSeenMapResource? seen) == false)
            {
                seen = new PlayerSeenMapResource { GameId = gameId, PlayerId = playerId, CampaignMapId = find.CampaignMapId, Slot = find.Slot };
                context.PlayerSeenMapResources.Add(seen);
            }

            seen.MapResourceTypeId = find.TypeId;
        }
    }

    /// <summary>
    /// What every Player's search of the Game shares, or <see langword="null"/> where the Game does not exist.
    /// </summary>
    private async Task<SearchGround?> ReadGroundAsync(AscendantEmpireContext context, int gameId, int roundNumber, CancellationToken cancelToken)
    {
        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, gameId, cancelToken);

        if (geometry is null)
        {
            return null;
        }

        long gameSeed = await context.GameIndex.Where(game => game.Id == gameId).Select(game => game.GenerationSeed).SingleAsync(cancelToken);

        IQueryable<Settlement> settlements = context.Settlements
            .WhereComplete()
            .Where(settlement => settlement.GameId == gameId && settlement.StructureInstance.RemovedOnTurnId == null);

        List<int> settlementTileIds = await settlements.Select(settlement => settlement.StructureInstance.CampaignMapTileId).ToListAsync(cancelToken);

        List<WorkedTile> workedTiles = await settlements
            .Join(
                context.SettlementExpansionTiles.Where(tile => tile.Status == SettlementExpansionStatus.Harvested || tile.Status == SettlementExpansionStatus.PartiallyHarvested),
                settlement => settlement.Id,
                tile => tile.SettlementId,
                (settlement, tile) => new { settlement.StructureInstance.OwnedByPlayerId, tile.SettlementId, tile.CampaignMapId, tile.CampaignMap.OwnedBySettlementId })
            .Where(tile => tile.OwnedBySettlementId == tile.SettlementId)
            .Select(tile => new WorkedTile(tile.OwnedByPlayerId, tile.CampaignMapId))
            .ToListAsync(cancelToken);

        return new SearchGround(gameId, roundNumber, gameSeed, geometry, settlementTileIds.Select(geometry.GetCoord).ToHashSet(), workedTiles);
    }

    /// <param name="SettlementLocations">Where every Player's completed Settlements stand.</param>
    private sealed record SearchGround(
        int GameId,
        int RoundNumber,
        long GameSeed,
        CampaignMapGeometry Geometry,
        IReadOnlySet<Coord> SettlementLocations,
        IReadOnlyCollection<WorkedTile> WorkedTiles);

    private sealed record WorkedTile(int PlayerId, int CampaignMapId);

    private sealed record Candidate(int InstanceId, int CampaignMapId, byte Slot, int TypeId, int CategoryId, bool IsStratified, bool IsFoundOnSight, decimal DiscoveryLikelihood);

    /// <summary>
    /// One of a Player's modifiers to Discovery Likelihood, for either a type or a category.
    /// </summary>
    private sealed record LikelihoodModifier(int? TypeId, int? CategoryId, long FlatValue, long PercentValue);

    /// <param name="DiscoveryLikelihood">The layer's own, or null for the first, which uses its type's.</param>
    private sealed record LayerRow(int InstanceId, int LayerNumber, long Quantity, decimal? DiscoveryLikelihood);
}
