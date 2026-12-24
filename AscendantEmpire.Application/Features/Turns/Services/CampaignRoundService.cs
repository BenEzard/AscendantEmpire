using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndTurn;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartTurn;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <inheritdoc cref="ICampaignRoundService" />
internal class CampaignRoundService(
    ILogger<CampaignRoundService> logger,
    IPlayerTurnService playerTurnService,
    ITurnServicePipeline<IStartCampaignRoundProcess> startCampaignRoundPipeline,
    ITurnServicePipeline<IEndCampaignRoundProcess> endCampaignRoundPipeline,
    ITurnServicePipeline<IStartCampaignTurnProcess> startCampaignTurnPipeline,
    ITurnServicePipeline<IEndCampaignTurnProcess> endCampaignTurnPipeline)
    : TurnRoundService<IStartCampaignRoundProcess, IEndCampaignRoundProcess, IStartCampaignTurnProcess, IEndCampaignTurnProcess>(
        logger,
        _LANE_SETTINGS,
        playerTurnService,
        startCampaignRoundPipeline,
        endCampaignRoundPipeline,
        startCampaignTurnPipeline,
        endCampaignTurnPipeline), ICampaignRoundService
{
    /// <summary>
    /// How long a Player has to take their Turn before it is scheduled to end.
    /// </summary>
    /// <remarks>
    /// The single source of truth for the Turn clock. Nothing enforces it yet - no code writes <see cref="TurnQueueParticipantStatus.TurnCompleted_Timeout"/> .
    /// </remarks>
    private const int _TURN_MAX_DURATION_HOURS = 24; // TODO: Make the turn time configurable as a property of the Game.

    private static readonly TurnLaneSettings _LANE_SETTINGS = new(
        TurnDuration: TimeSpan.FromHours(_TURN_MAX_DURATION_HOURS),
        StartRound: TurnPipelineType.StartCampaignRound,
        EndRound: TurnPipelineType.EndCampaignRound,
        StartTurn: TurnPipelineType.StartCampaignTurn,
        EndTurn: TurnPipelineType.EndCampaignTurn);

    protected override IQueryable<TurnQueue> OpenLanes(AscendantEmpireContext context)
    {
        return CampaignTurnQueueQuery.Active(context);
    }

    /// <inheritdoc />
    public async Task<ServiceResultBase> StartGameAsync(AscendantEmpireContext context, int gameId, CancellationToken cancelToken = default)
    {
        try
        {
            return await RunInTransactionAsync(context, () => OpenGameAsync(context, gameId, cancelToken), cancelToken);
        }
        catch (InvalidOperationException ex)
        {
            string error = $"Multiple active Campaign Turn Queues were found for Game Id {gameId}, so the Game cannot be started.";
            logger.LogError(ex, "{Error}", error);
            return ServiceResultBase.Fail(error);
        }
        catch (Exception ex)
        {
            string error = $"An exception occurred while starting Game Id {gameId}.";
            logger.LogError(ex, "{Error}", error);
            return ServiceResultBase.Fail(error);
        }
    }

    private async Task<ServiceResultBase> OpenGameAsync(AscendantEmpireContext context, int gameId, CancellationToken cancelToken)
    {
        // Move the Game on only if it is still waiting for Players. Making the status change the thing that decides whether we go on is what keeps this safe:
        // if two final player definitions interleave, the database lets exactly one of them past this update, and the loser leaves the Game alone rather than opening Round 1 a second time.
        int gamesStarted = await context.GameIndex
            .Where(g => g.Id == gameId)
            .Where(g => g.PlayStatus == GamePlayStatus.AwaitingPlayers)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(g => g.PlayStatus, GamePlayStatus.InProgress),
                cancelToken);

        if (gamesStarted == 0)
        {
            logger.LogInformation("Game Id {GameId} was asked to start but is not awaiting players, so it has been left alone.", gameId);
            return ServiceResultBase.Succeed();
        }

        // The Campaign Turn Queue and its Participants were built during setup, so Round 1 already exists and only needs opening.
        var queue = await CampaignTurnQueueQuery.Active(context, gameId)
            .Select(q => new { q.Id, q.CurrentRoundNumber })
            .SingleOrDefaultAsync(cancelToken);

        if (queue is null)
        {
            string error = $"No active Campaign Turn Queue was found for Game Id {gameId}, so the Game cannot be started.";
            logger.LogError("{Error}", error);
            return ServiceResultBase.Fail(error);
        }

        // Opened at its existing Round number rather than the next one: setup created the Queue on Round 1 and nobody has played it.
        ServiceResultBase startRoundResult = await StartRoundAsync(context, queue.Id, queue.CurrentRoundNumber, cancelToken);

        if (startRoundResult.HasSucceeded == false)
        {
            string error = $"An error occurred while opening the first Round of Game Id {gameId}.";
            logger.LogError("{Error} Errors: {Errors}", error, string.Join(Environment.NewLine, startRoundResult.Errors));

            return ServiceResultBase.Fail(startRoundResult.Errors);
        }

        logger.LogInformation("Game Id {GameId} started on Round {RoundNumber}.", gameId, queue.CurrentRoundNumber);

        return ServiceResultBase.Succeed();
    }
}
