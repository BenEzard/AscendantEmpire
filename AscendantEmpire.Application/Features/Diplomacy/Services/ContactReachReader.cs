using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Classes;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.BackendContracts.CampaignMaps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Diplomacy.Services;

/// <inheritdoc cref="IContactReachReader" />
internal class ContactReachReader(
    IPlayerRelationshipReader relationshipReader,
    ISpottedForceReader spottedForceReader,
    ISightDataReader sightDataReader,
    IFieldOfViewService fieldOfViewService,
    ILogger<ContactReachReader> logger
) : IContactReachReader
{
    private static readonly IReadOnlyDictionary<int, IReadOnlySet<int>> _NOBODY = new Dictionary<int, IReadOnlySet<int>>();

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<int, IReadOnlySet<int>>> GetPlayersInReachAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlyCollection<int> campaignMapTileIds,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(campaignMapTileIds);

        IReadOnlySet<int> unmetPlayerIds = await relationshipReader.GetUnmetPlayerIdsAsync(context, gameId, playerId, cancelToken);

        if (unmetPlayerIds.Count == 0)
        {
            return _NOBODY;
        }

        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, gameId, cancelToken);

        if (geometry is null)
        {
            logger.LogWarning("The map of Game Id {GameId} could not be read, so nobody is in reach of contact.", gameId);

            return _NOBODY;
        }

        Dictionary<int, HashSet<int>> nearbyByTileId = campaignMapTileIds.Distinct().ToDictionary(tileId => tileId, tileId => GetTileAndNeighbours(tileId, geometry));
        int[] nearbyTileIds = [.. nearbyByTileId.Values.SelectMany(tileIds => tileIds).Distinct()];

        ILookup<int, ReachForce> forcesByTileId = await GetForcesAsync(context, gameId, playerId, unmetPlayerIds, nearbyTileIds, cancelToken);
        IReadOnlyDictionary<int, ReachTile> landByTileId = await GetLandAsync(context, gameId, playerId, unmetPlayerIds, nearbyTileIds, geometry, cancelToken);

        return nearbyByTileId
            .Select(tile => new
            {
                TileId = tile.Key,
                PlayerIds = ContactReachRules.FindPlayersInReach(
                    unmetPlayerIds,
                    [.. tile.Value.SelectMany(nearbyTileId => forcesByTileId[nearbyTileId])],
                    [.. tile.Value.Where(landByTileId.ContainsKey).Select(nearbyTileId => landByTileId[nearbyTileId])])
            })
            .Where(tile => tile.PlayerIds.Count > 0)
            .ToDictionary(tile => tile.TileId, tile => tile.PlayerIds);
    }

    private static HashSet<int> GetTileAndNeighbours(int campaignMapTileId, CampaignMapGeometry geometry)
    {
        IReadOnlyCollection<Coord> neighbours = MapDirections.GetNeighbours(
            geometry.GetCoord(campaignMapTileId),
            geometry.Width,
            geometry.Height,
            geometry.WrapsHorizontally,
            geometry.WrapsVertically);

        return [campaignMapTileId, .. neighbours.Select(geometry.GetCampaignMapId)];
    }

    private async Task<ILookup<int, ReachForce>> GetForcesAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlySet<int> unmetPlayerIds,
        int[] nearbyTileIds,
        CancellationToken cancelToken)
    {
        var units = await context.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == gameId && nearbyTileIds.Contains(unit.CampaignMapTileId) && unit.HealthyCount + unit.InjuredCount > 0 && unmetPlayerIds.Contains(unit.PlayerId))
            .Select(unit => new { unit.Id, unit.CommandId, unit.PlayerId, unit.CampaignMapTileId })
            .ToListAsync(cancelToken);

        IReadOnlySet<ForceKey> spotted = units.Count == 0 ? new HashSet<ForceKey>() : await spottedForceReader.GetSpottedAsync(context, gameId, playerId, cancelToken);

        return units.ToLookup(unit => unit.CampaignMapTileId, unit => new ReachForce(unit.PlayerId, spotted.Contains(ForceKey.Of(unit.Id, unit.CommandId))));
    }

    /// <summary>
    /// The nearby tiles an unmet Player owns or has built on, each marked with whether the Player can see it.
    /// </summary>
    private async Task<IReadOnlyDictionary<int, ReachTile>> GetLandAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlySet<int> unmetPlayerIds,
        int[] nearbyTileIds,
        CampaignMapGeometry geometry,
        CancellationToken cancelToken)
    {
        Dictionary<int, int> ownerByTileId = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == gameId && nearbyTileIds.Contains(tile.CampaignMapId) && tile.OwnedByPlayerId != null && unmetPlayerIds.Contains(tile.OwnedByPlayerId.Value))
            .ToDictionaryAsync(tile => tile.CampaignMapId, tile => tile.OwnedByPlayerId!.Value, cancelToken);

        var structures = await context.StructureInstances
            .AsNoTracking()
            .Where(structure => structure.GameId == gameId && nearbyTileIds.Contains(structure.CampaignMapTileId))
            .Where(structure => structure.RemovedOnTurnId == null && structure.BattleMapTileId == null && unmetPlayerIds.Contains(structure.OwnedByPlayerId))
            .Select(structure => new { structure.CampaignMapTileId, structure.OwnedByPlayerId })
            .ToListAsync(cancelToken);

        if (ownerByTileId.Count == 0 && structures.Count == 0)
        {
            return new Dictionary<int, ReachTile>();
        }

        ServiceResult<IReadOnlyCollection<ObserverFieldOfView>> fieldOfViewResult = await fieldOfViewService.GetPlayerFieldOfViewAsync(gameId, playerId, geometry, cancelToken);

        if (fieldOfViewResult.HasSucceeded == false || fieldOfViewResult.SuccessValue is null)
        {
            logger.LogWarning("The Sight of Player Id {PlayerId} in Game Id {GameId} could not be read, so land nearby is treated as unseen. Errors: {Errors}",
                playerId, gameId, string.Join("; ", fieldOfViewResult.Errors));

            return new Dictionary<int, ReachTile>();
        }

        HashSet<int> seenTileIds = [.. fieldOfViewResult.SuccessValue.SelectMany(observer => observer.SeenTiles).Select(tile => tile.CampaignMapId)];
        ILookup<int, int> structureOwnersByTileId = structures.ToLookup(structure => structure.CampaignMapTileId, structure => structure.OwnedByPlayerId);

        return ownerByTileId.Keys
            .Union(structures.Select(structure => structure.CampaignMapTileId))
            .ToDictionary(
                tileId => tileId,
                tileId => new ReachTile(ownerByTileId.TryGetValue(tileId, out int ownerPlayerId) ? ownerPlayerId : null, [.. structureOwnersByTileId[tileId]], seenTileIds.Contains(tileId)));
    }
}
