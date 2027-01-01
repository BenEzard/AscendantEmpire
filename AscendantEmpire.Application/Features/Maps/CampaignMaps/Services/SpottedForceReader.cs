using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;

/// <inheritdoc cref="ISpottedForceReader" />
internal class SpottedForceReader : ISpottedForceReader
{
    /// <inheritdoc />
    public async Task<IReadOnlySet<int>> GetSpottedCommandIdsAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        return await context.PlayerSpottedForces
            .Where(row => row.GameId == gameId && row.PlayerId == playerId)
            .Select(row => row.CommandId)
            .ToHashSetAsync(cancelToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<int>> GetSpottedUnitIdsAsync(AscendantEmpireContext context, int gameId, int playerId, IReadOnlyCollection<int> unitInstanceIds, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(unitInstanceIds);

        if (unitInstanceIds.Count == 0)
        {
            return new HashSet<int>();
        }

        IReadOnlySet<int> spottedCommandIds = await GetSpottedCommandIdsAsync(context, gameId, playerId, cancelToken);

        if (spottedCommandIds.Count == 0)
        {
            return new HashSet<int>();
        }

        var units = await context.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == gameId && unitInstanceIds.Contains(unit.Id))
            .Select(unit => new { unit.Id, unit.CommandId })
            .ToListAsync(cancelToken);

        return units.Where(unit => spottedCommandIds.Contains(unit.CommandId)).Select(unit => unit.Id).ToHashSet();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<PlayerSpottedForce>> GetSpottedRowsAsync(
        AscendantEmpireContext context,
        int gameId,
        IReadOnlyCollection<int> playerIds,
        IReadOnlyCollection<int> commandIds,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(playerIds);
        ArgumentNullException.ThrowIfNull(commandIds);

        return await context.PlayerSpottedForces
            .AsNoTracking()
            .Where(row => row.GameId == gameId && playerIds.Contains(row.PlayerId) && commandIds.Contains(row.CommandId))
            .ToListAsync(cancelToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<UnitInstance>> GetDefendersOnTileAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        int campaignMapTileId,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        List<UnitInstance> enemies = await context.UnitInstances
            .Where(unit => unit.GameId == gameId
                && unit.CampaignMapTileId == campaignMapTileId
                && unit.PlayerId != playerId
                && unit.HealthyCount + unit.InjuredCount > 0
                && unit.BattleId == null)
            .OrderBy(unit => unit.Id)
            .ToListAsync(cancelToken);

        if (enemies.Count == 0)
        {
            return enemies;
        }

        IReadOnlySet<int> spottedCommandIds = await GetSpottedCommandIdsAsync(context, gameId, playerId, cancelToken);

        return enemies.Any(enemy => spottedCommandIds.Contains(enemy.CommandId)) ? enemies : [];
    }
}
