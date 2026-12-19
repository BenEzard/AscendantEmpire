using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;

/// <inheritdoc cref="ISpottedForceReader" />
internal class SpottedForceReader : ISpottedForceReader
{
    /// <inheritdoc />
    public async Task<IReadOnlySet<ForceKey>> GetSpottedAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var rows = await context.PlayerSpottedForces
            .AsNoTracking()
            .Where(row => row.GameId == gameId && row.PlayerId == playerId)
            .Select(row => new { row.UnitInstanceId, row.CommandId })
            .ToListAsync(cancelToken);

        return rows.Select(row => KeyOf(row.UnitInstanceId, row.CommandId)).ToHashSet();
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

        IReadOnlySet<ForceKey> spotted = await GetSpottedAsync(context, gameId, playerId, cancelToken);

        if (spotted.Count == 0)
        {
            return new HashSet<int>();
        }

        var units = await context.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == gameId && unitInstanceIds.Contains(unit.Id))
            .Select(unit => new { unit.Id, unit.CommandId })
            .ToListAsync(cancelToken);

        return units.Where(unit => spotted.Contains(ForceKey.Of(unit.Id, unit.CommandId))).Select(unit => unit.Id).ToHashSet();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<PlayerSpottedForce>> GetSpottedRowsAsync(
        AscendantEmpireContext context,
        int gameId,
        IReadOnlyCollection<int> playerIds,
        IReadOnlyCollection<ForceKey> forces,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(playerIds);
        ArgumentNullException.ThrowIfNull(forces);

        int[] unitIds = [.. forces.Where(force => force.Kind == RecordType.Unit).Select(force => force.Id)];
        int[] commandIds = [.. forces.Where(force => force.Kind == RecordType.Command).Select(force => force.Id)];

        return await context.PlayerSpottedForces
            .AsNoTracking()
            .Where(row => row.GameId == gameId && playerIds.Contains(row.PlayerId))
            .Where(row => (row.UnitInstanceId != null && unitIds.Contains(row.UnitInstanceId.Value)) || (row.CommandId != null && commandIds.Contains(row.CommandId.Value)))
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
                && unit.BattleMapTileId == null)
            .OrderBy(unit => unit.Id)
            .ToListAsync(cancelToken);

        if (enemies.Count == 0)
        {
            return enemies;
        }

        IReadOnlySet<ForceKey> spotted = await GetSpottedAsync(context, gameId, playerId, cancelToken);

        return enemies.Any(enemy => spotted.Contains(ForceKey.Of(enemy.Id, enemy.CommandId))) ? enemies : [];
    }

    internal static ForceKey KeyOf(PlayerSpottedForce row)
    {
        ArgumentNullException.ThrowIfNull(row);

        return KeyOf(row.UnitInstanceId, row.CommandId);
    }

    private static ForceKey KeyOf(int? unitInstanceId, int? commandId)
    {
        return commandId is int id ? new ForceKey(RecordType.Command, id) : new ForceKey(RecordType.Unit, unitInstanceId!.Value);
    }
}
