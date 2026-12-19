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
    /// The entry direction of attackers with no step onto the tile to place them by.
    /// </summary>
    private const MoveDirection _DEFAULT_ENTRY_DIRECTION = MoveDirection.North;

    /// <inheritdoc />
    public async Task<MoveDirection> GetEntryDirectionAsync(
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

        int? fromTileId = await context.MovementHistory
            .AsNoTracking()
            .Where(row => row.GameId == gameId
                && attackingUnitIds.Contains(row.UnitInstanceId)
                && row.EventType == ForceHistoryEventType.Moved
                && row.CampaignMapTileId == campaignMapTileId)
            .OrderByDescending(row => row.PlayerTurnId)
            .ThenByDescending(row => row.TurnSequence)
            .Select(row => row.FromCampaignMapTileId)
            .FirstOrDefaultAsync(cancelToken);

        if (fromTileId is null)
        {
            return _DEFAULT_ENTRY_DIRECTION;
        }

        var tiles = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == gameId && (tile.CampaignMapId == fromTileId || tile.CampaignMapId == campaignMapTileId))
            .Select(tile => new { tile.CampaignMapId, tile.XCoord, tile.YCoord })
            .ToListAsync(cancelToken);

        var from = tiles.SingleOrDefault(tile => tile.CampaignMapId == fromTileId);
        var to = tiles.SingleOrDefault(tile => tile.CampaignMapId == campaignMapTileId);

        if (from is null || to is null)
        {
            return _DEFAULT_ENTRY_DIRECTION;
        }

        bool isStep = MapDirections.TryGetStepDirection(
            new Coord(from.XCoord, from.YCoord),
            new Coord(to.XCoord, to.YCoord),
            gameInfo.MapWidth,
            gameInfo.MapHeight,
            gameInfo.HasHorizontalWrapping,
            gameInfo.HasVerticalWrapping,
            out MoveDirection direction);

        return isStep ? direction : _DEFAULT_ENTRY_DIRECTION;
    }
}
