using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <summary>
/// The hand-over campaign and battle lanes share: opening a Round, starting a Turn, ending it, and rolling into the next Round.
/// </summary>
/// <remarks>
/// <para>
/// A subclass supplies only what differs between lanes: which Turn Queues are its own, the Turn timer, and the pipelines.
/// </para>
/// <para>
/// Every read and write goes through the caller's context. A second connection would miss the hand-over's uncommitted writes, or block on the rows it has locked.
/// </para>
/// </remarks>
internal abstract class TurnRoundService<TStartRoundProcess, TEndRoundProcess, TStartTurnProcess, TEndTurnProcess>(
    ILogger logger,
    TurnLaneSettings settings,
    IPlayerTurnService playerTurnService,
    ITurnServicePipeline<TStartRoundProcess> startRoundPipeline,
    ITurnServicePipeline<TEndRoundProcess> endRoundPipeline,
    ITurnServicePipeline<TStartTurnProcess> startTurnPipeline,
    ITurnServicePipeline<TEndTurnProcess> endTurnPipeline) : ITurnRoundService
    where TStartRoundProcess : IPipelineProcess
    where TEndRoundProcess : IPipelineProcess
    where TStartTurnProcess : IPipelineProcess
    where TEndTurnProcess : IPipelineProcess
{
    private const int _MAX_ATTEMPTS = 3;
    private const int _RETRY_DELAY_MILLISECONDS = 100;

    /// <summary>
    /// The Turn Queues of this kind of lane that are still in play.
    /// </summary>
    protected abstract IQueryable<TurnQueue> OpenLanes(AscendantEmpireContext context);

    /// <inheritdoc />
    public async Task<ServiceResultBase> StartRoundAsync(AscendantEmpireContext context, int turnQueueId, int roundNumber, CancellationToken cancelToken = default)
    {
        try
        {
            return await RunInTransactionAsync(context, () => OpenRoundAsync(context, turnQueueId, roundNumber, cancelToken), cancelToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Opening Round {RoundNumber} on Turn Queue Id {TurnQueueId} threw.", roundNumber, turnQueueId);

            return ServiceResultBase.Fail($"An error occurred while opening Round {roundNumber} on Turn Queue Id {turnQueueId}.");
        }
    }

    /// <inheritdoc />
    public async Task<ServiceResult<EndedTurn>> EndTurnAsync(AscendantEmpireContext context, int turnQueueId, int playerId, CancellationToken cancelToken = default)
    {
        try
        {
            return await RunInTransactionAsync(context, () => HandOverAsync(context, turnQueueId, playerId, cancelToken), cancelToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ending the Turn of Player Id {PlayerId} on Turn Queue Id {TurnQueueId} threw.", playerId, turnQueueId);

            return ServiceResult<EndedTurn>.Fail($"An error occurred while ending the Turn on Turn Queue Id {turnQueueId}. The Turn is still open.");
        }
    }

    /// <summary>
    /// Runs the work in the caller's transaction, or in one of its own that commits only if the work succeeds.
    /// </summary>
    /// <remarks>
    /// Work in its own transaction is run again when SQL Server cancels it, as it does to a deadlock victim. Nothing of the cancelled attempt was kept, so running it again cannot do anything twice.
    /// Work in the caller's transaction is not, because the caller's earlier writes were lost with it.
    /// </remarks>
    protected async Task<TResult> RunInTransactionAsync<TResult>(AscendantEmpireContext context, Func<Task<TResult>> work, CancellationToken cancelToken)
        where TResult : ServiceResultBase
    {
        if (context.Database.CurrentTransaction is not null)
        {
            return await work();
        }

        for (int attempt = 1; ; attempt++)
        {
            await using (IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancelToken))
            {
                TResult? result = null;

                try
                {
                    result = await work();
                }
                catch (Exception ex) when (attempt < _MAX_ATTEMPTS && WasCancelledByServer(transaction))
                {
                    logger.LogWarning(ex, "SQL Server cancelled the transaction on attempt {Attempt} of {MaxAttempts}.", attempt, _MAX_ATTEMPTS);
                }

                if (result is not null && result.HasSucceeded)
                {
                    await transaction.CommitAsync(cancelToken);

                    return result;
                }

                if (result is not null && (attempt == _MAX_ATTEMPTS || WasCancelledByServer(transaction) == false))
                {
                    return result;
                }
            }

            logger.LogWarning("Running the work again after attempt {Attempt} of {MaxAttempts} was cancelled.", attempt, _MAX_ATTEMPTS);

            context.ChangeTracker.Clear();
            await Task.Delay(_RETRY_DELAY_MILLISECONDS * attempt, cancelToken);
        }
    }

    /// <summary>
    /// Whether SQL Server has already rolled the transaction back itself, rather than a step having failed inside it.
    /// </summary>
    /// <remarks>
    /// Read from the transaction, because the pipeline and the services under it turn exceptions into failed results, so the deadlock error itself may never arrive here.
    /// </remarks>
    private static bool WasCancelledByServer(IDbContextTransaction transaction)
    {
        return transaction.GetDbTransaction().Connection is null;
    }

    private async Task<ServiceResult<EndedTurn>> HandOverAsync(AscendantEmpireContext context, int turnQueueId, int playerId, CancellationToken cancelToken)
    {
        LaneTurn? currentTurn = await GetCurrentTurnAsync(context, turnQueueId, cancelToken);

        if (currentTurn is null)
        {
            return ServiceResult<EndedTurn>.NotFound($"Turn Queue Id {turnQueueId} has no Turn in progress.");
        }

        if (currentTurn.PlayerId != playerId)
        {
            return ServiceResult<EndedTurn>.Fail($"It is not Player Id {playerId}'s Turn.");
        }

        ServiceResultBase result = await CloseTurnAsync(context, currentTurn, cancelToken);

        if (result.HasSucceeded == false)
        {
            return ServiceResult<EndedTurn>.Fail(result.Errors);
        }

        LaneTurn? nextTurn = await GetNextPendingTurnAsync(context, turnQueueId, afterTurnOrder: currentTurn.TurnOrder, cancelToken);

        result = nextTurn is null ? await RollRoundOverAsync(context, currentTurn, cancelToken) : await StartTurnAsync(context, nextTurn, cancelToken);

        return result.HasSucceeded ? ServiceResult<EndedTurn>.Succeed(new EndedTurn(RoundEnded: nextTurn is null)) : ServiceResult<EndedTurn>.Fail(result.Errors);
    }

    private async Task<ServiceResultBase> OpenRoundAsync(AscendantEmpireContext context, int turnQueueId, int roundNumber, CancellationToken cancelToken)
    {
        var lane = await OpenLanes(context)
            .Where(queue => queue.Id == turnQueueId)
            .Select(queue => new { queue.GameId, queue.BattleId })
            .SingleOrDefaultAsync(cancelToken);

        if (lane is null)
        {
            return Refuse(turnQueueId, "No open Turn Queue was found, so the Round cannot be opened.");
        }

        List<int> participantIds = await ActiveParticipants(context, turnQueueId).Select(participant => participant.Id).ToListAsync(cancelToken);

        if (participantIds.Count == 0)
        {
            return Refuse(turnQueueId, "The Turn Queue has no active Participants, so the Round cannot be opened.");
        }

        // Every active Participant owes a Turn again. One row at a time, because a single update over them all can scan other lanes' rows and deadlock with one rolling over at the same time.
        foreach (int participantId in participantIds)
        {
            await context.TurnQueueParticipants
                .Where(participant => participant.Id == participantId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(participant => participant.Status, TurnQueueParticipantStatus.Pending), cancelToken);
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;

        await context.TurnQueues
            .Where(queue => queue.Id == turnQueueId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(queue => queue.CurrentRoundNumber, roundNumber)
                .SetProperty(queue => queue.UpdatedAt, now),
                cancelToken);

        var startRoundContext = new TurnPipelineContextData(settings.StartRound, lane.GameId, roundNumber) { BattleId = lane.BattleId, TurnQueueId = turnQueueId, SharedDbContext = context };
        ServiceResultBase startRoundResult = await startRoundPipeline.ProcessPipelineAsync(startRoundContext);

        if (startRoundResult.HasSucceeded == false)
        {
            return startRoundResult;
        }

        LaneTurn? firstTurn = await GetNextPendingTurnAsync(context, turnQueueId, afterTurnOrder: null, cancelToken);

        if (firstTurn is null)
        {
            return Refuse(turnQueueId, "Nobody was found to lead the Round.");
        }

        return await StartTurnAsync(context, firstTurn, cancelToken);
    }

    private async Task<ServiceResultBase> StartTurnAsync(AscendantEmpireContext context, LaneTurn turn, CancellationToken cancelToken)
    {
        // Opened before the pipeline runs, so everything that happens during the Turn happens inside it.
        ServiceResult<int> openTurnResult = await playerTurnService.OpenPlayerTurnAsync(context, turn.TurnQueueId, turn.PlayerId, turn.RoundNumber, cancelToken);

        if (openTurnResult.HasSucceeded == false)
        {
            return openTurnResult;
        }

        ServiceResultBase startTurnResult = await startTurnPipeline.ProcessPipelineAsync(TurnContext(context, settings.StartTurn, turn, openTurnResult.SuccessValue));

        if (startTurnResult.HasSucceeded == false)
        {
            return startTurnResult;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset? scheduledEnd = now + settings.TurnDuration;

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
                .SetProperty(queue => queue.CurrentScheduledTurnEndAt, scheduledEnd)
                .SetProperty(queue => queue.CurrentActualTurnEndAt, (DateTimeOffset?)null)
                .SetProperty(queue => queue.UpdatedAt, now),
                cancelToken);

        // TODO: Notify the Player that their Turn has started.
        //       The established "something changed" pattern is enqueueing on IBackgroundProcessingChannel and letting the client poll, as useProcessStatus does.
        return ServiceResultBase.Succeed();
    }

    private async Task<ServiceResultBase> CloseTurnAsync(AscendantEmpireContext context, LaneTurn turn, CancellationToken cancelToken)
    {
        if (turn.PlayerTurnId is not int playerTurnId)
        {
            return Refuse(turn.TurnQueueId, $"Player Id {turn.PlayerId} has no open Player Turn, so the Turn cannot be ended.");
        }

        if (await TryClaimTurnAsync(context, turn, cancelToken) == false)
        {
            return Refuse(turn.TurnQueueId, "The Turn has already ended.");
        }

        ServiceResultBase endTurnResult = await endTurnPipeline.ProcessPipelineAsync(TurnContext(context, settings.EndTurn, turn, playerTurnId));

        if (endTurnResult.HasSucceeded == false)
        {
            return endTurnResult;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;

        await context.TurnQueues
            .Where(queue => queue.Id == turn.TurnQueueId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(queue => queue.CurrentTurnStartAt, (DateTimeOffset?)null)
                .SetProperty(queue => queue.CurrentActualTurnEndAt, now)
                .SetProperty(queue => queue.UpdatedAt, now),
                cancelToken);

        return await playerTurnService.ClosePlayerTurnAsync(context, turn.TurnQueueId, turn.PlayerId, cancelToken);
    }

    /// <summary>
    /// Marks the Turn completed, if nobody else has, before any end-of-Turn work runs.
    /// </summary>
    /// <remarks>
    /// The update locks the row until the hand-over commits, so of two simultaneous requests the second waits here and then matches nothing. The Round check covers a lane with one Participant, who is
    /// taking a Turn again by then.
    /// </remarks>
    private static async Task<bool> TryClaimTurnAsync(AscendantEmpireContext context, LaneTurn turn, CancellationToken cancelToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        int claimed = await context.TurnQueueParticipants
            .Where(participant => participant.Id == turn.TurnQueueParticipantId)
            .Where(participant => participant.Status == TurnQueueParticipantStatus.TakingTurn)
            .Where(participant => participant.LastCompletedRoundNumber == null || participant.LastCompletedRoundNumber < turn.RoundNumber)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(participant => participant.Status, TurnQueueParticipantStatus.TurnCompleted_Manual)
                .SetProperty(participant => participant.LastCompletedRoundNumber, turn.RoundNumber)
                .SetProperty(participant => participant.LastTurnEndedAt, now),
                cancelToken);

        return claimed > 0;
    }

    private async Task<ServiceResultBase> RollRoundOverAsync(AscendantEmpireContext context, LaneTurn lastTurn, CancellationToken cancelToken)
    {
        var endRoundContext = new TurnPipelineContextData(settings.EndRound, lastTurn.GameId, lastTurn.RoundNumber)
        {
            BattleId = lastTurn.BattleId,
            TurnQueueId = lastTurn.TurnQueueId,
            SharedDbContext = context
        };
        ServiceResultBase endRoundResult = await endRoundPipeline.ProcessPipelineAsync(endRoundContext);

        if (endRoundResult.HasSucceeded == false)
        {
            return endRoundResult;
        }

        return await OpenRoundAsync(context, lastTurn.TurnQueueId, lastTurn.RoundNumber + 1, cancelToken);
    }

    private Task<LaneTurn?> GetCurrentTurnAsync(AscendantEmpireContext context, int turnQueueId, CancellationToken cancelToken)
    {
        return ActiveParticipants(context, turnQueueId)
            .Where(participant => participant.Status == TurnQueueParticipantStatus.TakingTurn)
            .Select(participant => new LaneTurn(
                participant.TurnQueue.GameId,
                participant.TurnQueue.BattleId,
                participant.TurnQueueId,
                participant.Id,
                participant.PlayerId,
                participant.TurnOrder,
                participant.TurnQueue.CurrentRoundNumber,
                context.PlayerTurns.Where(turn => turn.TurnQueueId == participant.TurnQueueId && turn.EndedAt == null).Select(turn => (int?)turn.Id).FirstOrDefault()))
            .SingleOrDefaultAsync(cancelToken);
    }

    private Task<LaneTurn?> GetNextPendingTurnAsync(AscendantEmpireContext context, int turnQueueId, int? afterTurnOrder, CancellationToken cancelToken)
    {
        return ActiveParticipants(context, turnQueueId)
            .Where(participant => participant.Status == TurnQueueParticipantStatus.Pending)
            .Where(participant => afterTurnOrder == null || participant.TurnOrder > afterTurnOrder)
            .OrderBy(participant => participant.TurnOrder)
            .Select(participant => new LaneTurn(
                participant.TurnQueue.GameId,
                participant.TurnQueue.BattleId,
                participant.TurnQueueId,
                participant.Id,
                participant.PlayerId,
                participant.TurnOrder,
                participant.TurnQueue.CurrentRoundNumber,
                null))
            .FirstOrDefaultAsync(cancelToken);
    }

    private IQueryable<TurnQueueParticipant> ActiveParticipants(AscendantEmpireContext context, int turnQueueId)
    {
        return OpenLanes(context)
            .Where(queue => queue.Id == turnQueueId)
            .SelectMany(queue => queue.TurnQueueParticipants)
            .Where(participant => participant.IsActiveInLane);
    }

    private static TurnPipelineContextData TurnContext(AscendantEmpireContext context, TurnPipelineType pipelineType, LaneTurn turn, int playerTurnId)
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
        logger.LogWarning("Turn Queue Id {TurnQueueId}: {Reason}", turnQueueId, error);

        return ServiceResultBase.Fail(error);
    }
}
