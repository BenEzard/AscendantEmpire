using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Turns;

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
}
