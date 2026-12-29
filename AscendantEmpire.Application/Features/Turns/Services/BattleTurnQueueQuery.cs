using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <summary>
/// The predicate that picks out the open battle lanes a Player takes Turns on.
/// </summary>
/// <remarks>
/// The battle counterpart of <see cref="CampaignTurnQueueQuery"/>. A lane the Player is not active on never matches, so asking cannot reveal where others are fighting.
/// </remarks>
internal static class BattleTurnQueueQuery
{
    public static IQueryable<TurnQueue> OpenForPlayer(AscendantEmpireContext context, int gameId, int playerId)
    {
        return context.TurnQueues
            .Where(queue => queue.GameId == gameId)
            .Where(queue => queue.QueueType == TurnQueueType.Battle)
            .Where(queue => queue.BattleId != null)
            .Where(queue => queue.IsCompleted == false)
            .Where(queue => queue.TurnQueueParticipants.Any(participant => participant.PlayerId == playerId && participant.IsActiveInLane));
    }

    /// <summary>
    /// Whether it is the Player's turn in the Battle.
    /// </summary>
    public static Task<bool> IsTakingTurnAsync(AscendantEmpireContext context, int gameId, int playerId, int battleId, CancellationToken cancelToken)
    {
        return OpenForPlayer(context, gameId, playerId)
            .Where(queue => queue.BattleId == battleId)
            .SelectMany(queue => queue.TurnQueueParticipants)
            .AnyAsync(participant => participant.PlayerId == playerId && participant.IsActiveInLane && participant.Status == TurnQueueParticipantStatus.TakingTurn, cancelToken);
    }

    /// <summary>
    /// The Player's open Turn in the Battle, or null when they have none.
    /// </summary>
    public static Task<int?> GetOpenTurnIdAsync(AscendantEmpireContext context, int gameId, int playerId, int battleId, CancellationToken cancelToken)
    {
        IQueryable<int> queueIds = OpenForPlayer(context, gameId, playerId)
            .Where(queue => queue.BattleId == battleId)
            .Select(queue => queue.Id);

        return context.PlayerTurns
            .Where(turn => queueIds.Contains(turn.TurnQueueId) && turn.PlayerId == playerId && turn.EndedAt == null)
            .Select(turn => (int?)turn.Id)
            .SingleOrDefaultAsync(cancelToken);
    }
}
