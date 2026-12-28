using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Battles.Services;

/// <inheritdoc cref="IBattleEntryDirectionReader" />
internal class BattleEntryDirectionReader : IBattleEntryDirectionReader
{
    /// <summary>
    /// The entry direction of attackers when none of them has a step onto the tile to place them by.
    /// </summary>
    private const MoveDirection _DEFAULT_ENTRY_DIRECTION = MoveDirection.North;

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<int, MoveDirection>> GetEntryDirectionsAsync(
        AscendantEmpireContext context,
        int gameId,
        int campaignMapTileId,
        IReadOnlyCollection<int> attackingUnitIds,
        GameContext gameInfo,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(attackingUnitIds);
        ArgumentNullException.ThrowIfNull(gameInfo);

        var steps = await context.MovementHistory
            .AsNoTracking()
            .Where(row => row.GameId == gameId
                && attackingUnitIds.Contains(row.UnitInstanceId)
                && row.EventType == ForceHistoryEventType.Moved
                && row.CampaignMapTileId == campaignMapTileId)
            .OrderByDescending(row => row.PlayerTurnId)
            .ThenByDescending(row => row.TurnSequence)
            .Select(row => new { row.UnitInstanceId, row.FromCampaignMapTileId })
            .ToListAsync(cancelToken);

        // Newest first, so the first step kept for each Unit is its latest.
        var latestSteps = steps.DistinctBy(step => step.UnitInstanceId).ToList();
        int?[] tileIds = [campaignMapTileId, .. latestSteps.Select(step => step.FromCampaignMapTileId)];

        Dictionary<int, Coord> coordsByTileId = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == gameId && tileIds.Contains(tile.CampaignMapId))
            .Select(tile => new { tile.CampaignMapId, tile.XCoord, tile.YCoord })
            .ToDictionaryAsync(tile => tile.CampaignMapId,tile => new Coord(tile.XCoord, tile.YCoord), cancelToken);

        Dictionary<int, MoveDirection> directionsByUnitId = [];
        MoveDirection? latestDirection = null;

        foreach (var step in latestSteps)
        {
            if (step.FromCampaignMapTileId is int fromTileId
                && coordsByTileId.TryGetValue(fromTileId, out Coord? from)
                && coordsByTileId.TryGetValue(campaignMapTileId, out Coord? to)
                && MapDirections.TryGetStepDirection(
                    from,
                    to,
                    gameInfo.MapWidth,
                    gameInfo.MapHeight,
                    gameInfo.HasHorizontalWrapping,
                    gameInfo.HasVerticalWrapping,
                    out MoveDirection direction))
            {
                directionsByUnitId[step.UnitInstanceId] = direction;
                latestDirection ??= direction;
            }
        }

        foreach (int unitId in attackingUnitIds)
        {
            directionsByUnitId.TryAdd(unitId, latestDirection ?? _DEFAULT_ENTRY_DIRECTION);
        }

        return directionsByUnitId;
    }
}
