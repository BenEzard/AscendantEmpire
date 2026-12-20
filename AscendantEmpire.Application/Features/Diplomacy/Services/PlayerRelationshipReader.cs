using AscendantEmpire.Application.Data;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Diplomacy.Services;

/// <inheritdoc cref="IPlayerRelationshipReader" />
internal class PlayerRelationshipReader : IPlayerRelationshipReader
{
    /// <inheritdoc />
    public async Task<IReadOnlySet<int>> GetMetPlayerIdsAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        return await context.PlayerRelationships
            .AsNoTracking()
            .Where(relationship => relationship.GameId == gameId && relationship.PlayerId == playerId && relationship.FirstContactRound != null)
            .Select(relationship => relationship.OtherPlayerId)
            .ToHashSetAsync(cancelToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<int>> GetUnmetPlayerIdsAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        return await context.Players
            .AsNoTracking()
            .Where(player => player.GameId == gameId && player.Id != playerId)
            .Where(player => !context.PlayerRelationships.Any(relationship =>
                relationship.PlayerId == playerId && relationship.OtherPlayerId == player.Id && relationship.FirstContactRound != null))
            .Select(player => player.Id)
            .ToHashSetAsync(cancelToken);
    }
}
