using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.BattleActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Application.Options;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps;

/// <summary>
/// Reads the battle map of a campaign tile as one Player knows it, exploring whatever their Units on it can see.
/// </summary>
public record GetPlayerBattleMapRequest(int GameId, int PlayerId, int X, int Y) : IRequest<ServiceResult<PlayerBattleMapView>>;

internal sealed class GetPlayerBattleMapHandler(
    ILogger<GetPlayerBattleMapHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IBattleMapTerrainReader terrainReader,
    IPlayerBattleMapService playerBattleMapService,
    ICampaignTurnService campaignTurnService,
    IOptions<GameSettings> gameSettings,
    IMediator mediator
) : IRequestHandler<GetPlayerBattleMapRequest, ServiceResult<PlayerBattleMapView>>
{
    public async Task<ServiceResult<PlayerBattleMapView>> Handle(GetPlayerBattleMapRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // Before anything else is read, so that a map the Player has no view of can never fail in a way that shows it exists.
        bool hasView = await context.BattleMapIndex
            .Where(index => index.GenerationStatus == MapCreationStatus.Complete
                && index.CampaignMap!.GameId == request.GameId
                && index.CampaignMap.XCoord == request.X
                && index.CampaignMap.YCoord == request.Y)
            .AnyAsync(index => context.PlayerBattleMaps.Any(view => view.PlayerId == request.PlayerId && view.BattleMapIndexId == index.Id), cancelToken);

        if (hasView == false)
        {
            return ServiceResult<PlayerBattleMapView>.NotFound(BattleMapTerrain.NOT_FOUND_MESSAGE);
        }

        ServiceResult<BattleMapTerrain> terrainResult = await terrainReader.GetAsync(context, request.GameId, request.X, request.Y, cancelToken);

        if (terrainResult.HasSucceeded == false)
        {
            return terrainResult.StatusCode == ServiceResultStatus.NotFound
                ? ServiceResult<PlayerBattleMapView>.NotFound(terrainResult.Errors)
                : ServiceResult<PlayerBattleMapView>.Fail(terrainResult.Errors);
        }

        BattleMapTerrain terrain = terrainResult.SuccessValue!;
        List<UnitOnMap> units = await ReadUnitsAsync(context, request.GameId, terrain, cancelToken);
        ILookup<ForceKey, BattleSight> sightsByObserver = GetSights(terrain, units.Where(unit => unit.Details.OwnerPlayerId == request.PlayerId));
        Dictionary<ForceKey, HashSet<int>> watchedByObserver = sightsByObserver.ToDictionary(sights => sights.Key, sights => sights.SelectMany(sight => sight.Watched).ToHashSet());
        int[] exploredPositions = [.. sightsByObserver.SelectMany(sights => sights).SelectMany(sight => sight.Explored).Distinct()];

        ServiceResult<int> exploreResult = await ExploreAsync(context, request, terrain, exploredPositions, cancelToken);

        if (exploreResult.HasSucceeded == false)
        {
            return ServiceResult<PlayerBattleMapView>.Fail(exploreResult.Errors);
        }

        // Read back after exploring, so what the Player's Units have just seen is included.
        HashSet<int> exploredTileIds = await context.PlayerBattleMaps
            .Where(view => view.PlayerId == request.PlayerId && view.BattleMapIndexId == terrain.BattleMapIndexId && view.FirstSeenOnTurnId != null)
            .Select(view => view.BattleMapId)
            .ToHashSetAsync(cancelToken);

        int? battleId = await BattleTurnQueueQuery.OpenForPlayer(context, request.GameId, request.PlayerId)
            .Where(queue => queue.Battle!.CampaignMapTileId == terrain.CampaignMapId)
            .Select(queue => queue.BattleId)
            .SingleOrDefaultAsync(cancelToken);

        bool isOwnTurn = battleId is int openBattleId && await BattleTurnQueueQuery.IsTakingTurnAsync(context, request.GameId, request.PlayerId, openBattleId, cancelToken);

        List<UndeployedUnit> undeployedUnits = await context.BattleUnits
            .Where(unit => battleId != null && unit.BattleId == battleId && unit.UnitInstance.PlayerId == request.PlayerId)
            .Where(unit => unit.BattleMapTileId == null && unit.HealthyCount + unit.InjuredCount > 0)
            .OrderBy(unit => unit.UnitInstanceId)
            .ThenBy(unit => unit.Id)
            .Select(unit => new UndeployedUnit
            {
                Id = unit.Id,
                UnitInstanceId = unit.UnitInstanceId,
                DeploymentArea = unit.UnitInstance.DeploymentArea!.Value,
                CommandId = unit.UnitInstance.CommandId,
                ForceName = ForceNaming.Describe(
                    unit.UnitInstance.Command!.Name,
                    unit.UnitInstance.Command.Units.Count(member => member.HealthyCount + member.InjuredCount > 0),
                    unit.UnitInstance.UnitTemplate.Compiled!.DisplayName,
                    unit.UnitInstance.UnitTemplate.Compiled.OrganisationTag!.LeadershipModel),
                BattleGroupNumber = unit.BattleGroupNumber,
                UnitTemplateId = unit.UnitInstance.UnitTemplateId,
                HealthyTroops = unit.HealthyCount,
                InjuredTroops = unit.InjuredCount,
                InitialStrength = unit.Size
            })
            .ToListAsync(cancelToken);

        return ServiceResult<PlayerBattleMapView>.Succeed(new PlayerBattleMapView
        {
            BattleId = battleId,
            Size = terrain.Grid.Size,
            Tiles = [.. terrain.Tiles.Select(tile => ToPlayerTile(tile, exploredTileIds.Contains(tile.Id)))],
            Observers = [.. watchedByObserver.Select(watched => new BattleMapObserver
            {
                RecordType = watched.Key.Kind,
                Id = watched.Key.Id,
                WatchedTiles = [.. watched.Value.Order().Select(position => new Coord(terrain.Tiles[position].X, terrain.Tiles[position].Y))],
                Enemies = [.. units
                    .Where(unit => unit.Details.OwnerPlayerId != request.PlayerId && watched.Value.Contains(unit.Position))
                    .Select(unit => ToEnemy(unit.Details))]
            })],
            Units = [.. units.Where(unit => unit.Details.OwnerPlayerId == request.PlayerId).Select(unit => unit.Details)],
            GroupSteps = await GetGroupStepsAsync(context, request.PlayerId, terrain, units, watchedByObserver, exploredTileIds, isOwnTurn, cancelToken),
            UndeployedUnits = undeployedUnits
        });
    }

    /// <summary>
    /// Judges the explored tiles around each of the Player's groups, and the actions they could take, by the same rules as the orders themselves.
    /// </summary>
    /// <remarks>
    /// A Force on one of them counts only if this group's own Force sees it, so that an enemy the map is not showing is not given away.
    /// </remarks>
    private async Task<List<BattleMapGroupSteps>> GetGroupStepsAsync(
        AscendantEmpireContext context,
        int playerId,
        BattleMapTerrain terrain,
        List<UnitOnMap> units,
        Dictionary<ForceKey, HashSet<int>> watchedByObserver,
        HashSet<int> exploredTileIds,
        bool isOwnTurn,
        CancellationToken cancelToken)
    {
        List<UnitOnMap> ownUnits = [.. units.Where(unit => unit.Details.OwnerPlayerId == playerId)];
        int[] ownUnitIds = [.. ownUnits.Select(unit => unit.Details.Id)];

        Dictionary<int, BattleUnit> battleUnitsById = await context.BattleUnits
            .AsNoTracking()
            .Include(unit => unit.UnitInstance)
            .Where(unit => ownUnitIds.Contains(unit.Id))
            .ToDictionaryAsync(unit => unit.Id, cancelToken);

        Dictionary<int, BattleMovementProfile> profilesByTemplateId = await BattleGroupStepRules.ReadProfilesAsync(context, playerId, battleUnitsById.Values, cancelToken);
        Dictionary<int, IReadOnlyCollection<int>> tierSizesByTagId = await FormationSizes.ReadCommissionedAsync(mediator, playerId, profilesByTemplateId.Values.Select(profile => profile.OrganisationTag), cancelToken);
        List<BattleMapGroupSteps> groupSteps = [];
        Dictionary<int, string> faultsByBattleUnitId = [];

        foreach (var group in ownUnits.GroupBy(unit => (Force: ForceKey.Of(unit.Details.UnitInstanceId, unit.Details.CommandId), unit.Details.BattleGroupNumber, unit.Position)))
        {
            BattleMapTerrainTile origin = terrain.Tiles[group.Key.Position];
            BattleUnit[] members = [.. group.Select(unit => battleUnitsById[unit.Details.Id])];
            HashSet<int> watched = watchedByObserver[group.Key.Force];
            HashSet<int> occupied = [.. units.Where(unit => unit.Details.OwnerPlayerId == playerId || watched.Contains(unit.Position)).Select(unit => unit.Position)];
            List<BattleMapStep> steps = [];

            foreach (MoveDirection direction in Enum.GetValues<MoveDirection>())
            {
                (int deltaX, int deltaY) = MapDirections.GetDelta(direction);
                int x = origin.X + deltaX;
                int y = origin.Y + deltaY;
                int position = (y * terrain.Grid.Size) + x;

                if (x < 0 || y < 0 || x >= terrain.Grid.Size || y >= terrain.Grid.Size || !exploredTileIds.Contains(terrain.Tiles[position].Id))
                {
                    continue;
                }

                if (!BattleGroupStepRules.IsInsideBorder(terrain.Grid.Size, x, y))
                {
                    steps.Add(ClosedToAll(members, x, y, BattleGroupStepRules.OUTSIDE_BATTLEFIELD_MESSAGE));

                    continue;
                }

                if (occupied.Contains(position))
                {
                    steps.Add(ClosedToAll(members, x, y, BattleGroupStepRules.OCCUPIED_MESSAGE));

                    continue;
                }

                BattleStep step = BattleGroupStepRules.GetStep(terrain, fromX: origin.X, fromY: origin.Y, toX: x, toY: y);
                BattleGroupStepOutcome outcome = BattleGroupStepRules.Evaluate(members, profilesByTemplateId, step);
                BattleGroupStepOutcome splitOutcome = BattleGroupStepRules.Evaluate(members, profilesByTemplateId, step, surcharge: ScaledAmount.FromRaw(BattleSplitRules.COST_RAW));

                foreach (BattleGroupStepRefusal fault in outcome.Refusals.Where(refusal => refusal.IsRuleFault))
                {
                    faultsByBattleUnitId[fault.BattleUnitId] = fault.Message;
                }

                bool isClosedByTerrain = outcome.Refusals.Any(refusal => !refusal.IsShortOfMovement);

                steps.Add(new BattleMapStep
                {
                    X = x,
                    Y = y,
                    Cost = outcome.Refusals.Count == 0 ? outcome.CostsByBattleUnitId.Values.Max().ToDecimal() : null,
                    IsBlocked = isClosedByTerrain,
                    IsClosedByTerrain = isClosedByTerrain,
                    Refusals = outcome.DescribeForForce(),
                    EntryRefusals = [.. splitOutcome.Refusals.Select(refusal => new BattleMapEntryRefusal { BattleUnitId = refusal.BattleUnitId, Reason = refusal.Message })]
                });
            }

            groupSteps.Add(new BattleMapGroupSteps
            {
                BattleUnitIds = [.. members.Select(member => member.Id)],
                Steps = steps,
                Actions = GetActions(BattleGroupStepRules.DescribeForSplit(members, profilesByTemplateId, tierSizesByTagId), isOwnTurn, hasOpenTile: steps.Exists(step => step.EntryRefusals.Count < members.Length))
            });
        }

        // Once per Unit, because the same fault usually repeats on all eight tiles.
        foreach ((int battleUnitId, string message) in faultsByBattleUnitId)
        {
            logger.LogError("The battle movement rules could not judge the tiles around Battle Unit Id {BattleUnitId}: {Reason}", battleUnitId, message);
        }

        return groupSteps;
    }

    private static BattleMapStep ClosedToAll(BattleUnit[] members, int x, int y, string reason)
    {
        return new BattleMapStep
        {
            X = x,
            Y = y,
            IsBlocked = true,
            Refusals = [reason],
            EntryRefusals = [.. members.Select(member => new BattleMapEntryRefusal { BattleUnitId = member.Id, Reason = reason })]
        };
    }

    private static BattleMapAction[] GetActions(BattleSplitMember[] members, bool isOwnTurn, bool hasOpenTile)
    {
        ForceActionAvailability? split = BattleSplitRules.Evaluate(members, isOwnTurn, hasOpenTile);

        if (split is null)
        {
            return [];
        }

        return
        [
            new BattleMapAction
            {
                ActionType = BattleActionType.SplitForce,
                Label = "Split Force",
                DisplayOrder = (int)BattleActionType.SplitForce,
                IsEnabled = split.IsEnabled,
                DisabledReasons = split.DisabledReasons
            }
        ];
    }

    /// <summary>
    /// Every Unit with troops left on the map, whoever owns it.
    /// </summary>
    private async Task<List<UnitOnMap>> ReadUnitsAsync(AscendantEmpireContext context, int gameId, BattleMapTerrain terrain, CancellationToken cancelToken)
    {
        var rows = await context.BattleUnits
            .AsNoTracking()
            .Where(unit => unit.UnitInstance.GameId == gameId
                && unit.UnitInstance.CampaignMapTileId == terrain.CampaignMapId
                && unit.BattleMapTileId != null
                && unit.HealthyCount + unit.InjuredCount > 0)
            .OrderBy(unit => unit.UnitInstanceId)
            .ThenBy(unit => unit.Id)
            .Select(unit => new
            {
                unit.Id,
                unit.UnitInstanceId,
                unit.UnitInstance.PlayerId,
                unit.UnitInstance.CommandId,
                CommandName = unit.UnitInstance.Command!.Name,
                CommandUnitCount = unit.UnitInstance.Command.Units.Count(member => member.HealthyCount + member.InjuredCount > 0),
                TemplateName = unit.UnitInstance.UnitTemplate.Compiled!.DisplayName,
                unit.UnitInstance.UnitTemplate.Compiled!.OrganisationTag!.LeadershipModel,
                unit.BattleGroupNumber,
                BattleMapTileId = unit.BattleMapTileId!.Value,
                unit.UnitInstance.UnitTemplateId,
                unit.HealthyCount,
                unit.InjuredCount,
                unit.Size,
                unit.BattleMovementRemaining,
                unit.UnitInstance.UnitTemplate.Compiled!.BattlefieldMovementPoints,
                SightRaw = unit.UnitInstance.UnitTemplate.Compiled!.TotalSight
            })
            .ToListAsync(cancelToken);

        Dictionary<int, int> positionsByTileId = terrain.Tiles.Select((tile, position) => (tile.Id, position)).ToDictionary(tile => tile.Id, tile => tile.position);
        List<UnitOnMap> units = [];

        foreach (var row in rows)
        {
            if (!positionsByTileId.TryGetValue(row.BattleMapTileId, out int position))
            {
                logger.LogWarning(
                    "Unit Instance Id {UnitInstanceId} stands on Battle Map Tile Id {BattleMapTileId}, which is not on Battle Map Index Id {BattleMapIndexId} of its campaign tile, so it sees nothing.",
                    row.UnitInstanceId,
                    row.BattleMapTileId,
                    terrain.BattleMapIndexId);

                continue;
            }

            OwnBattleMapUnit details = new()
            {
                Id = row.Id,
                UnitInstanceId = row.UnitInstanceId,
                X = terrain.Tiles[position].X,
                Y = terrain.Tiles[position].Y,
                OwnerPlayerId = row.PlayerId,
                CommandId = row.CommandId,
                ForceName = ForceNaming.Describe(row.CommandName, row.CommandUnitCount, row.TemplateName, row.LeadershipModel),
                BattleGroupNumber = row.BattleGroupNumber,
                UnitTemplateId = row.UnitTemplateId,
                HealthyTroops = row.HealthyCount,
                InjuredTroops = row.InjuredCount,
                InitialStrength = row.Size,
                BattleMovementRemaining = ScaledAmount.FromRaw(row.BattleMovementRemaining).ToDecimal(),
                BattleMovementPoints = ScaledAmount.FromRaw(row.BattlefieldMovementPoints).ToDecimal()
            };

            units.Add(new UnitOnMap(details, position, row.SightRaw));
        }

        return units;
    }

    /// <summary>
    /// What each Unit sees, under the Force that shares it. The groups of a divided Force come under the same one.
    /// </summary>
    private ILookup<ForceKey, BattleSight> GetSights(BattleMapTerrain terrain, IEnumerable<UnitOnMap> ownUnits)
    {
        int multiplier = gameSettings.Value.BattleMapSettings.BattlefieldSightMultiplier;

        return ownUnits.ToLookup(
            unit => ForceKey.Of(unit.Details.UnitInstanceId, unit.Details.CommandId),
            unit => BattleFieldOfView.GetSight(
                terrain.Grid,
                unit.Position,
                BattleFieldOfView.GetRange(unit.SightRaw, multiplier, terrain.Grid.Altitudes[unit.Position])));
    }

    private async Task<ServiceResult<int>> ExploreAsync(
        AscendantEmpireContext context,
        GetPlayerBattleMapRequest request,
        BattleMapTerrain terrain,
        IReadOnlyCollection<int> seenPositions,
        CancellationToken cancelToken)
    {
        if (seenPositions.Count == 0)
        {
            return ServiceResult<int>.Succeed(0);
        }

        ServiceResult<int> turnResult = await campaignTurnService.GetObservationTurnIdAsync(context, request.GameId, request.PlayerId, cancelToken);

        if (turnResult.HasSucceeded == false)
        {
            return turnResult;
        }

        return await playerBattleMapService.ExploreAsync(
            context,
            terrain.BattleMapIndexId,
            request.PlayerId,
            [.. seenPositions.Select(position => terrain.Tiles[position].Id)],
            turnResult.SuccessValue,
            cancelToken);
    }

    private static PlayerBattleMapTile ToPlayerTile(BattleMapTerrainTile tile, bool isExplored)
    {
        return new PlayerBattleMapTile
        {
            X = tile.X,
            Y = tile.Y,
            BiomeTypeId = isExplored ? tile.BiomeTypeId : null,
            BattleMapBiomeTypeId = isExplored ? tile.BattleMapBiomeTypeId : null,
            AltitudeLevel = isExplored ? tile.AltitudeLevel : null,
            HasTree = isExplored ? tile.HasTree : null
        };
    }

    /// <summary>
    /// The same Unit without its Command, its movement or which Unit it is a piece of, which are not for its enemies to know.
    /// </summary>
    private static BattleMapUnit ToEnemy(OwnBattleMapUnit unit)
    {
        return new BattleMapUnit
        {
            Id = unit.Id,
            X = unit.X,
            Y = unit.Y,
            OwnerPlayerId = unit.OwnerPlayerId,
            UnitTemplateId = unit.UnitTemplateId,
            HealthyTroops = unit.HealthyTroops,
            InjuredTroops = unit.InjuredTroops,
            InitialStrength = unit.InitialStrength
        };
    }

    /// <param name="Position">Its tile's index in the terrain.</param>
    /// <param name="SightRaw">Its Sight, scaled as it is stored.</param>
    private readonly record struct UnitOnMap(OwnBattleMapUnit Details, int Position, long SightRaw);
}
