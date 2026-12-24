using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.EndRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.EndTurn;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartTurn;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <inheritdoc cref="IBattleRoundService" />
internal class BattleRoundService(
    ILogger<BattleRoundService> logger,
    IPlayerTurnService playerTurnService,
    ITurnServicePipeline<IStartBattleRoundProcess> startBattleRoundPipeline,
    ITurnServicePipeline<IEndBattleRoundProcess> endBattleRoundPipeline,
    ITurnServicePipeline<IStartBattleTurnProcess> startBattleTurnPipeline,
    ITurnServicePipeline<IEndBattleTurnProcess> endBattleTurnPipeline) : IBattleRoundService
{
    /// <inheritdoc />
    public async Task<ServiceResultBase> StartRoundAsync(AscendantEmpireContext context, int turnQueueId, int roundNumber, CancellationToken cancelToken = default)
    {
        try
        {
            var lane = await OpenLane(context, turnQueueId)
                .Select(queue => new { queue.GameId, BattleId = queue.BattleId!.Value })
                .SingleOrDefaultAsync(cancelToken);

            if (lane is null)
            {
                return Refuse(turnQueueId, "No open battle Turn Queue was found, so the Round cannot be opened.");
            }

            // Every active Participant owes a Turn again; the next-turn lookup only considers Pending ones.
            int updated = await ActiveParticipants(context, turnQueueId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(participant => participant.Status, TurnQueueParticipantStatus.Pending), cancelToken);

            if (updated == 0)
            {
                return Refuse(turnQueueId, "The battle Turn Queue has no active Participants, so the Round cannot be opened.");
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;

            await context.TurnQueues
                .Where(queue => queue.Id == turnQueueId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(queue => queue.CurrentRoundNumber, roundNumber)
                    .SetProperty(queue => queue.UpdatedAt, now),
                    cancelToken);

            var startRoundContext = new TurnPipelineContextData(TurnPipelineType.StartBattleRound, lane.GameId, roundNumber) { BattleId = lane.BattleId, TurnQueueId = turnQueueId, SharedDbContext = context };
            ServiceResultBase startRoundResult = await startBattleRoundPipeline.ProcessPipelineAsync(startRoundContext);

            if (startRoundResult.HasSucceeded == false)
            {
                return startRoundResult;
            }

            BattleTurn? firstTurn = await GetNextPendingTurnAsync(context, turnQueueId, afterTurnOrder: 0, cancelToken);

            if (firstTurn is null)
            {
                return Refuse(turnQueueId, "Nobody was found to lead the battle Round.");
            }

            return await StartTurnAsync(context, firstTurn, cancelToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Opening battle Round {RoundNumber} on Turn Queue Id {TurnQueueId} threw.", roundNumber, turnQueueId);

            return ServiceResultBase.Fail($"An error occurred while opening battle Round {roundNumber} on Turn Queue Id {turnQueueId}.");
        }
    }

    /// <inheritdoc />
    public async Task<ServiceResultBase> EndTurnAsync(AscendantEmpireContext context, int turnQueueId, int playerId, CancellationToken cancelToken = default)
    {
        try
        {
            await using IDbContextTransaction? ownTransaction = context.Database.CurrentTransaction is null ? await context.Database.BeginTransactionAsync(cancelToken) : null;

            BattleTurn? currentTurn = await GetCurrentTurnAsync(context, turnQueueId, cancelToken);

            if (currentTurn is null)
            {
                return ServiceResultBase.NotFound($"Turn Queue Id {turnQueueId} has no battle Turn in progress.");
            }

            if (currentTurn.PlayerId != playerId)
            {
                return ServiceResultBase.Fail($"It is not Player Id {playerId}'s battle Turn.");
            }

            ServiceResultBase result = await CloseTurnAsync(context, currentTurn, cancelToken);

            if (result.HasSucceeded == false)
            {
                return result;
            }

            BattleTurn? nextTurn = await GetNextPendingTurnAsync(context, turnQueueId, afterTurnOrder: currentTurn.TurnOrder, cancelToken);

            result = nextTurn is null ? await RollRoundOverAsync(context, currentTurn, cancelToken) : await StartTurnAsync(context, nextTurn, cancelToken);

            if (result.HasSucceeded == false)
            {
                return result;
            }

            if (ownTransaction is not null)
            {
                await ownTransaction.CommitAsync(cancelToken);
            }

            return ServiceResultBase.Succeed();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ending the battle Turn of Player Id {PlayerId} on Turn Queue Id {TurnQueueId} threw.", playerId, turnQueueId);

            return ServiceResultBase.Fail($"An error occurred while ending the battle Turn on Turn Queue Id {turnQueueId}.");
        }
    }

    private async Task<ServiceResultBase> StartTurnAsync(AscendantEmpireContext context, BattleTurn turn, CancellationToken cancelToken)
    {
        ServiceResult<int> openTurnResult = await playerTurnService.OpenPlayerTurnAsync(context, turn.TurnQueueId, turn.PlayerId, turn.RoundNumber, cancelToken);

        if (openTurnResult.HasSucceeded == false)
        {
            return openTurnResult;
        }

        var startTurnContext = PipelineContext(context, TurnPipelineType.StartBattleTurn, turn, openTurnResult.SuccessValue);
        ServiceResultBase startTurnResult = await startBattleTurnPipeline.ProcessPipelineAsync(startTurnContext);

        if (startTurnResult.HasSucceeded == false)
        {
            return startTurnResult;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;

        await context.TurnQueueParticipants
            .Where(participant => participant.Id == turn.TurnQueueParticipantId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(participant => participant.Status, TurnQueueParticipantStatus.TakingTurn)
                .SetProperty(participant => participant.LastTurnStartedAt, now),
                cancelToken);

        await context.TurnQueues
            .Where(queue => queue.Id == turn.TurnQueueId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(queue => queue.CurrentTurnStartAt, now)
                .SetProperty(queue => queue.CurrentActualTurnEndAt, (DateTimeOffset?)null)
                .SetProperty(queue => queue.UpdatedAt, now),
                cancelToken);

        return ServiceResultBase.Succeed();
    }

    private async Task<ServiceResultBase> CloseTurnAsync(AscendantEmpireContext context, BattleTurn turn, CancellationToken cancelToken)
    {
        if (turn.PlayerTurnId is not int playerTurnId)
        {
            return Refuse(turn.TurnQueueId, $"Player Id {turn.PlayerId} has no open Player Turn, so the battle Turn cannot be ended.");
        }

        var endTurnContext = PipelineContext(context, TurnPipelineType.EndBattleTurn, turn, playerTurnId);
        ServiceResultBase endTurnResult = await endBattleTurnPipeline.ProcessPipelineAsync(endTurnContext);

        if (endTurnResult.HasSucceeded == false)
        {
            return endTurnResult;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;

        // An overlapping request may have ended this Turn since it was read; ending it again would skip the next Player.
        int updated = await context.TurnQueueParticipants
            .Where(participant => participant.Id == turn.TurnQueueParticipantId)
            .Where(participant => participant.Status == TurnQueueParticipantStatus.TakingTurn)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(participant => participant.Status, TurnQueueParticipantStatus.TurnCompleted_Manual)
                .SetProperty(participant => participant.LastCompletedRoundNumber, turn.RoundNumber)
                .SetProperty(participant => participant.LastTurnEndedAt, now),
                cancelToken);

        if (updated == 0)
        {
            return Refuse(turn.TurnQueueId, "This battle Turn has already ended.");
        }

        await context.TurnQueues
            .Where(queue => queue.Id == turn.TurnQueueId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(queue => queue.CurrentTurnStartAt, (DateTimeOffset?)null)
                .SetProperty(queue => queue.CurrentActualTurnEndAt, now)
                .SetProperty(queue => queue.UpdatedAt, now),
                cancelToken);

        return await playerTurnService.ClosePlayerTurnAsync(context, turn.TurnQueueId, turn.PlayerId, cancelToken);
    }

    private async Task<ServiceResultBase> RollRoundOverAsync(AscendantEmpireContext context, BattleTurn lastTurn, CancellationToken cancelToken)
    {
        var endRoundContext = new TurnPipelineContextData(TurnPipelineType.EndBattleRound, lastTurn.GameId, lastTurn.RoundNumber)
        {
            BattleId = lastTurn.BattleId,
            TurnQueueId = lastTurn.TurnQueueId,
            SharedDbContext = context
        };
        ServiceResultBase endRoundResult = await endBattleRoundPipeline.ProcessPipelineAsync(endRoundContext);

        if (endRoundResult.HasSucceeded == false)
        {
            return endRoundResult;
        }

        return await StartRoundAsync(context, lastTurn.TurnQueueId, lastTurn.RoundNumber + 1, cancelToken);
    }

    private static Task<BattleTurn?> GetCurrentTurnAsync(AscendantEmpireContext context, int turnQueueId, CancellationToken cancelToken)
    {
        return ActiveParticipants(context, turnQueueId)
            .Where(participant => participant.Status == TurnQueueParticipantStatus.TakingTurn)
            .Select(participant => new BattleTurn(
                participant.TurnQueue.GameId,
                participant.TurnQueue.BattleId!.Value,
                participant.TurnQueueId,
                participant.Id,
                participant.PlayerId,
                participant.TurnOrder,
                participant.TurnQueue.CurrentRoundNumber,
                context.PlayerTurns.Where(turn => turn.TurnQueueId == participant.TurnQueueId && turn.EndedAt == null).Select(turn => (int?)turn.Id).FirstOrDefault()))
            .SingleOrDefaultAsync(cancelToken);
    }

    private static Task<BattleTurn?> GetNextPendingTurnAsync(AscendantEmpireContext context, int turnQueueId, int afterTurnOrder, CancellationToken cancelToken)
    {
        return ActiveParticipants(context, turnQueueId)
            .Where(participant => participant.Status == TurnQueueParticipantStatus.Pending)
            .Where(participant => participant.TurnOrder > afterTurnOrder)
            .OrderBy(participant => participant.TurnOrder)
            .Select(participant => new BattleTurn(
                participant.TurnQueue.GameId,
                participant.TurnQueue.BattleId!.Value,
                participant.TurnQueueId,
                participant.Id,
                participant.PlayerId,
                participant.TurnOrder,
                participant.TurnQueue.CurrentRoundNumber,
                null))
            .FirstOrDefaultAsync(cancelToken);
    }

    private static IQueryable<TurnQueue> OpenLane(AscendantEmpireContext context, int turnQueueId)
    {
        return context.TurnQueues
            .Where(queue => queue.Id == turnQueueId)
            .Where(queue => queue.QueueType == TurnQueueType.Battle)
            .Where(queue => queue.BattleId != null)
            .Where(queue => queue.IsCompleted == false);
    }

    private static IQueryable<TurnQueueParticipant> ActiveParticipants(AscendantEmpireContext context, int turnQueueId)
    {
        return context.TurnQueueParticipants
            .Where(participant => participant.TurnQueueId == turnQueueId)
            .Where(participant => participant.TurnQueue.QueueType == TurnQueueType.Battle)
            .Where(participant => participant.TurnQueue.BattleId != null)
            .Where(participant => participant.TurnQueue.IsCompleted == false)
            .Where(participant => participant.IsActiveInLane);
    }

    private static TurnPipelineContextData PipelineContext(AscendantEmpireContext context, TurnPipelineType pipelineType, BattleTurn turn, int playerTurnId)
    {
        return new TurnPipelineContextData(pipelineType, turn.GameId, turn.PlayerId, turn.RoundNumber)
        {
            PlayerTurnId = playerTurnId,
            BattleId = turn.BattleId,
            TurnQueueId = turn.TurnQueueId,
            SharedDbContext = context
        };
    }

    private ServiceResultBase Refuse(int turnQueueId, string error)
    {
        logger.LogWarning("Battle Turn Queue Id {TurnQueueId}: {Reason}", turnQueueId, error);

        return ServiceResultBase.Fail(error);
    }
}
