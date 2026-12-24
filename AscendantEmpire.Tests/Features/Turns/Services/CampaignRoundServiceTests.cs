using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndTurn;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartTurn;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using System.Data.Common;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Turns.Services;

/// <summary>
/// Tests for <see cref="ICampaignRoundService"/>, the shared machinery behind both starting a Game and rolling a Round over.
/// </summary>
/// <remarks>
/// Every write here goes through <c>ExecuteUpdateAsync</c>, which the in-memory provider cannot run, so these need a real SQL Server.
/// The turn lookups are the real <see cref="CampaignTurnService"/> rather than a mock, because what makes these tests worth having is
/// that the service's writes and that service's reads agree about which Participant is taking their Turn.
/// </remarks>
[TestFixture]
public class CampaignRoundServiceTests : GameSqlServerTestBase
{
    private ITurnServicePipeline<IStartCampaignRoundProcess> _startCampaignRoundPipeline = null!;
    private ITurnServicePipeline<IEndCampaignRoundProcess> _endCampaignRoundPipeline = null!;
    private ITurnServicePipeline<IStartCampaignTurnProcess> _startCampaignTurnPipeline = null!;
    private ITurnServicePipeline<IEndCampaignTurnProcess> _endCampaignTurnPipeline = null!;
    private ICampaignTurnService _campaignTurnService = null!;
    private ICampaignRoundService _campaignRoundService = null!;

    private int _gameId;
    private int _queueId;
    private int _player1Id;
    private int _player2Id;
    private int _participant1Id; // TurnOrder 1
    private int _participant2Id; // TurnOrder 2

    private IPlayerTurnService _playerTurnService = null!;

    [SetUp]
    public async Task SetUp()
    {
        await SeedGameAsync(2, 2, 2);
        _gameId = await SeedGameWithPlayersAsync(2);

        await using AscendantEmpireContext seedContext = await DbFactory.CreateDbContextAsync();

        List<int> playerIds = [.. seedContext.Players
            .Where(p => p.GameId == _gameId)
            .OrderBy(p => p.Id)
            .Select(p => p.Id)];

        _player1Id = playerIds[0];
        _player2Id = playerIds[1];

        (_queueId, _participant1Id, _participant2Id) = await SeedTurnQueueAsync();

        _startCampaignRoundPipeline = Substitute.For<ITurnServicePipeline<IStartCampaignRoundProcess>>();
        _endCampaignRoundPipeline = Substitute.For<ITurnServicePipeline<IEndCampaignRoundProcess>>();
        _startCampaignTurnPipeline = Substitute.For<ITurnServicePipeline<IStartCampaignTurnProcess>>();
        _endCampaignTurnPipeline = Substitute.For<ITurnServicePipeline<IEndCampaignTurnProcess>>();

        _startCampaignRoundPipeline.ProcessPipelineAsync(Arg.Any<TurnPipelineContextData>()).Returns(ServiceResultBase.Succeed());
        _endCampaignRoundPipeline.ProcessPipelineAsync(Arg.Any<TurnPipelineContextData>()).Returns(ServiceResultBase.Succeed());
        _endCampaignTurnPipeline.ProcessPipelineAsync(Arg.Any<TurnPipelineContextData>()).Returns(ServiceResultBase.Succeed());
        _startCampaignTurnPipeline.ProcessPipelineAsync(Arg.Any<TurnPipelineContextData>()).Returns(ServiceResultBase.Succeed());

        _campaignTurnService = new CampaignTurnService(new NullLogger<CampaignTurnService>(), DbFactory);

        _playerTurnService = new PlayerTurnService(new NullLogger<PlayerTurnService>(), DbFactory);

        _campaignRoundService = new CampaignRoundService(
            new NullLogger<CampaignRoundService>(),
            _playerTurnService,
            _startCampaignRoundPipeline,
            _endCampaignRoundPipeline,
            _startCampaignTurnPipeline,
            _endCampaignTurnPipeline);
    }

    /// <summary>
    /// Seeds a Campaign Turn Queue on Round 1 with two Participants, both Pending and nobody taking a Turn - the state game setup leaves behind.
    /// </summary>
    private async Task<(int queueId, int participant1Id, int participant2Id)> SeedTurnQueueAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var queue = new TurnQueue
        {
            GameId = _gameId,
            QueueType = TurnQueueType.Campaign,
            BattleId = null,
            CurrentRoundNumber = 1,
            CurrentTurnStartAt = null,
            CurrentScheduledTurnEndAt = null,
            CurrentActualTurnEndAt = null,
            IsCompleted = false,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            TurnQueueParticipants =
            [
                new TurnQueueParticipant
                {
                    PlayerId = _player1Id,
                    TurnOrder = 1,
                    Status = TurnQueueParticipantStatus.Pending,
                    IsActiveInLane = true
                },
                new TurnQueueParticipant
                {
                    PlayerId = _player2Id,
                    TurnOrder = 2,
                    Status = TurnQueueParticipantStatus.Pending,
                    IsActiveInLane = true
                }
            ]
        };

        context.TurnQueues.Add(queue);
        await context.SaveChangesAsync();

        List<TurnQueueParticipant> participants = [.. queue.TurnQueueParticipants.OrderBy(p => p.TurnOrder)];

        return (queue.Id, participants[0].Id, participants[1].Id);
    }

    /// <summary>Puts the Game into the lobby state game setup now leaves it in.</summary>
    private async Task ArrangeAwaitingPlayersAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await context.GameIndex
            .Where(g => g.Id == _gameId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(g => g.CreationStatus, GameCreationStatus.SetupComplete)
                .SetProperty(g => g.PlayStatus, GamePlayStatus.AwaitingPlayers));
    }

    // =========================================================================
    // StartRoundAsync
    // =========================================================================

    [Test, Description("Opening a Round hands the Turn to the lowest active TurnOrder, because a Round with nobody taking a Turn is a Game nobody can play.")]
    public async Task ShouldGiveTheTurnToTheLowestTurnOrderWhenTheRoundOpens()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _campaignRoundService.StartRoundAsync(context, _queueId, roundNumber: 1);

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        TurnQueueParticipant participant1 = verifyContext.TurnQueueParticipants.First(p => p.Id == _participant1Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(participant1.Status, Is.EqualTo(TurnQueueParticipantStatus.TakingTurn), "The Player leading the Round should be taking their Turn.");
            Assert.That(participant1.LastTurnStartedAt, Is.Not.Null, "The leading Player's Turn should have been stamped as started.");
        }
    }

    [Test, Description("Everyone but the leader is left Pending, so each of them still owes a Turn in the Round that has just opened.")]
    public async Task ShouldLeaveEveryOtherParticipantPendingWhenTheRoundOpens()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await _campaignRoundService.StartRoundAsync(context, _queueId, roundNumber: 1);

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        TurnQueueParticipant participant2 = verifyContext.TurnQueueParticipants.First(p => p.Id == _participant2Id);

        Assert.That(participant2.Status, Is.EqualTo(TurnQueueParticipantStatus.Pending), "Player 2 has not played yet, so they should still owe a Turn.");
    }

    [Test, Description("A Participant who finished the previous Round is brought back to Pending, otherwise ending a Round would drop them out of the Game for good.")]
    public async Task ShouldBringCompletedParticipantsBackIntoPlayWhenTheRoundOpens()
    {
        await using (AscendantEmpireContext arrangeContext = await DbFactory.CreateDbContextAsync())
        {
            await arrangeContext.TurnQueueParticipants
                .Where(p => p.TurnQueueId == _queueId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.Status, TurnQueueParticipantStatus.TurnCompleted_Manual));
        }

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _campaignRoundService.StartRoundAsync(context, _queueId, roundNumber: 2);

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        TurnQueueParticipant participant1 = verifyContext.TurnQueueParticipants.First(p => p.Id == _participant1Id);
        TurnQueueParticipant participant2 = verifyContext.TurnQueueParticipants.First(p => p.Id == _participant2Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(participant1.Status, Is.EqualTo(TurnQueueParticipantStatus.TakingTurn), "The Round's leader should be taking their Turn again.");
            Assert.That(participant2.Status, Is.EqualTo(TurnQueueParticipantStatus.Pending), "Player 2 should owe a Turn in the new Round.");
        }
    }

    [Test, Description("The Queue moves on to the Round being opened and its Turn clock restarts, so the Round number and the clock cannot drift apart.")]
    public async Task ShouldAdvanceTheRoundAndRestartTheClockWhenTheRoundOpens()
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await _campaignRoundService.StartRoundAsync(context, _queueId, roundNumber: 3);

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        TurnQueue queue = verifyContext.TurnQueues.First(q => q.Id == _queueId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(queue.CurrentRoundNumber, Is.EqualTo(3), "The Queue should be on the Round it was asked to open.");
            Assert.That(queue.CurrentTurnStartAt, Is.Not.Null.And.GreaterThanOrEqualTo(before), "The Turn clock should have started.");
            Assert.That(queue.CurrentActualTurnEndAt, Is.Null, "Nobody has finished the Turn that just began.");
        }
    }

    [Test, Description("A Turn is scheduled to end 24 hours after it starts, which is the one duration the whole application now uses.")]
    public async Task ShouldScheduleTheTurnToEndTwentyFourHoursAfterItStarts()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await _campaignRoundService.StartRoundAsync(context, _queueId, roundNumber: 1);

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        TurnQueue queue = verifyContext.TurnQueues.First(q => q.Id == _queueId);

        Assert.That(queue.CurrentScheduledTurnEndAt!.Value - queue.CurrentTurnStartAt!.Value,
            Is.EqualTo(TimeSpan.FromHours(24)).Within(TimeSpan.FromSeconds(1)));
    }

    [Test, Description("The Round the service opens is the Round the current-turn lookup then reports, because the two disagreeing is what made a new Game unplayable.")]
    public async Task ShouldLeaveACurrentTurnTheTurnLookupCanFindWhenTheRoundOpens()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await _campaignRoundService.StartRoundAsync(context, _queueId, roundNumber: 1);

        ServiceResultBase.ServiceResult<BackendContracts.Turns.GetCurrentCampaignTurn.CurrentCampaignTurn> currentTurn =
            await _campaignTurnService.GetCurrentCampaignTurnAsync(_gameId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(currentTurn.HasSucceeded, Is.True, "There should be a current Turn to find.");
            Assert.That(currentTurn.SuccessValue!.PlayerId, Is.EqualTo(_player1Id), "The Player leading the Round should be the one whose Turn it is.");
        }
    }

    [Test, Description("A failing start-of-round pipeline stops the Round rather than being ignored, so a process that could not run never silently skips a Round.")]
    public async Task ShouldFailWhenTheStartRoundPipelineFails()
    {
        _startCampaignRoundPipeline
            .ProcessPipelineAsync(Arg.Any<TurnPipelineContextData>())
            .Returns(ServiceResultBase.Fail("start round pipeline failed"));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _campaignRoundService.StartRoundAsync(context, _queueId, roundNumber: 1);

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        TurnQueueParticipant participant1 = verifyContext.TurnQueueParticipants.First(p => p.Id == _participant1Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(participant1.Status, Is.EqualTo(TurnQueueParticipantStatus.Pending), "Nobody should have been handed the Turn once the Round has failed to open.");
        }
    }

    private async Task OpenFirstRoundAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _campaignRoundService.StartRoundAsync(context, _queueId, roundNumber: 1);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
    }

    private async Task<ServiceResult<EndedTurn>> EndTurnAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await _campaignRoundService.EndTurnAsync(context, _queueId, playerId);
    }

    /// <summary>
    /// Makes one pipeline of the hand-over answer with the given result.
    /// </summary>
    private void ArrangePipelineResult(TurnPipelineType stage, ServiceResultBase result)
    {
        switch (stage)
        {
            case TurnPipelineType.EndCampaignTurn:
                _endCampaignTurnPipeline.ProcessPipelineAsync(Arg.Any<TurnPipelineContextData>()).Returns(call => RecordEndOfTurnWorkAsync(call.Arg<TurnPipelineContextData>(), result));
                break;

            case TurnPipelineType.EndCampaignRound:
                _endCampaignRoundPipeline.ProcessPipelineAsync(Arg.Any<TurnPipelineContextData>()).Returns(result);
                break;

            case TurnPipelineType.StartCampaignRound:
                _startCampaignRoundPipeline.ProcessPipelineAsync(Arg.Any<TurnPipelineContextData>()).Returns(result);
                break;

            case TurnPipelineType.StartCampaignTurn:
                _startCampaignTurnPipeline.ProcessPipelineAsync(Arg.Any<TurnPipelineContextData>()).Returns(result);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(stage), stage, "Not a stage of the campaign hand-over.");
        }
    }

    /// <summary>
    /// Stands in for the end-of-Turn steps: adds one to a stored number each time it runs, so work that was kept, lost or done twice all show.
    /// </summary>
    private static async Task<ServiceResultBase> RecordEndOfTurnWorkAsync(TurnPipelineContextData data, ServiceResultBase result)
    {
        await data.SharedDbContext.PlayerTurns
            .Where(turn => turn.Id == data.PlayerTurnId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(turn => turn.LastAllocatedSequence, turn => turn.LastAllocatedSequence + 1));

        return result;
    }

    [TestCase(TurnPipelineType.EndCampaignTurn, Description = "A failure while the Turn is ending keeps nothing and leaves the Turn open to end again.")]
    [TestCase(TurnPipelineType.EndCampaignRound, Description = "A failure while the Round is ending keeps nothing, not even the end-of-Turn work before it.")]
    [TestCase(TurnPipelineType.StartCampaignRound, Description = "A failure while the next Round opens keeps nothing, so the Queue does not move on to a Round nobody can play.")]
    [TestCase(TurnPipelineType.StartCampaignTurn, Description = "A failure while the next Turn starts keeps nothing, so the Game is never left with nobody taking a Turn.")]
    public async Task ShouldLeaveTheTurnOpenAndRetryableWhenAStageOfTheHandOverFails(TurnPipelineType failingStage)
    {
        // The last Turn of the Round, because its hand-over goes through every stage.
        await OpenFirstRoundAsync();
        await EndTurnAsync(_player1Id);

        ArrangePipelineResult(TurnPipelineType.EndCampaignTurn, ServiceResultBase.Succeed());
        ArrangePipelineResult(failingStage, ServiceResultBase.Fail("stage failed"));

        ServiceResult<EndedTurn> failedResult = await EndTurnAsync(_player2Id);

        await using (AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync())
        {
            TurnQueue queue = await verifyContext.TurnQueues.SingleAsync(q => q.Id == _queueId);
            TurnQueueParticipant participant2 = await verifyContext.TurnQueueParticipants.SingleAsync(p => p.Id == _participant2Id);
            PlayerTurn openTurn = await verifyContext.PlayerTurns.SingleAsync(t => t.TurnQueueId == _queueId && t.EndedAt == null);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(failedResult.HasSucceeded, Is.False);
                Assert.That(queue.CurrentRoundNumber, Is.EqualTo(1));
                Assert.That(participant2.Status, Is.EqualTo(TurnQueueParticipantStatus.TakingTurn));
                Assert.That(openTurn.PlayerId, Is.EqualTo(_player2Id));
                Assert.That(openTurn.LastAllocatedSequence, Is.Zero, "The end-of-Turn work should have been rolled back.");
            }
        }

        ArrangePipelineResult(failingStage, ServiceResultBase.Succeed());

        ServiceResult<EndedTurn> retryResult = await EndTurnAsync(_player2Id);

        await using AscendantEmpireContext retryContext = await DbFactory.CreateDbContextAsync();
        PlayerTurn endedTurn = await retryContext.PlayerTurns.SingleAsync(t => t.TurnQueueId == _queueId && t.PlayerId == _player2Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(retryResult.HasSucceeded, Is.True, () => string.Join("; ", retryResult.Errors));
            Assert.That(retryResult.SuccessValue?.RoundEnded, Is.True);
            Assert.That(endedTurn.LastAllocatedSequence, Is.EqualTo(1), "The end-of-Turn work should have been done exactly once.");
        }
    }

    [Test, Description("Play only moves forward through the order: a Pending Participant earlier than the Player who just finished waits for the next Round, or a Round would never end.")]
    public async Task ShouldEndTheRoundWhenOnlyAnEarlierParticipantIsPending()
    {
        await OpenFirstRoundAsync();
        await EndTurnAsync(_player1Id);

        await using (AscendantEmpireContext arrangeContext = await DbFactory.CreateDbContextAsync())
        {
            await arrangeContext.TurnQueueParticipants
                .Where(p => p.Id == _participant1Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Status, TurnQueueParticipantStatus.Pending));
        }

        ServiceResult<EndedTurn> result = await EndTurnAsync(_player2Id);

        Assert.That(result.SuccessValue?.RoundEnded, Is.True, () => string.Join("; ", result.Errors));
    }

    [Test, Description("Two requests that both saw the Turn open end it once: the loser is refused and runs no end-of-Turn work, or a double click would feed and build twice.")]
    public async Task ShouldEndTheTurnOnceWhenTwoRequestsArriveTogether()
    {
        await OpenFirstRoundAsync();

        // Holds each request at its first write, so both have already read the Turn as open.
        var gate = new FirstWriteGate(expectedArrivals: 2);

        ServiceResult<EndedTurn>[] results = await Task.WhenAll(EndTurnThroughGateAsync(gate), EndTurnThroughGateAsync(gate));

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        TurnQueue queue = await verifyContext.TurnQueues.SingleAsync(q => q.Id == _queueId);
        TurnQueueParticipant participant2 = await verifyContext.TurnQueueParticipants.SingleAsync(p => p.Id == _participant2Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(results.Count(result => result.HasSucceeded), Is.EqualTo(1));
            Assert.That(results.Single(result => result.HasSucceeded == false).Errors, Is.EqualTo(new[] { "The Turn has already ended." }));
            Assert.That(participant2.Status, Is.EqualTo(TurnQueueParticipantStatus.TakingTurn));
            Assert.That(queue.CurrentRoundNumber, Is.EqualTo(1));
        }

        await _endCampaignTurnPipeline.Received(1).ProcessPipelineAsync(Arg.Any<TurnPipelineContextData>());
    }

    [TestCase(1, true, Description = "A hand-over cancelled as a deadlock victim is run again, so the Player's Turn ends without them asking twice and its work is done once.")]
    [TestCase(3, false, Description = "A hand-over that is cancelled every time gives up with the Turn still open, rather than retrying for ever.")]
    public async Task ShouldRunTheHandOverAgainWhenItIsADeadlockVictim(int deadlocks, bool shouldEndTheTurn)
    {
        await OpenFirstRoundAsync();

        // The real pipeline, because it turns the deadlock exception into an ordinary failure.
        var step = new DeadlockingStep(DbFactory, _player1Id, _player2Id, deadlocks);
        var service = new CampaignRoundService(
            new NullLogger<CampaignRoundService>(),
            _playerTurnService,
            _startCampaignRoundPipeline,
            _endCampaignRoundPipeline,
            _startCampaignTurnPipeline,
            new TurnServicePipeline<IEndCampaignTurnProcess>([step], NullLogger<TurnServicePipeline<IEndCampaignTurnProcess>>.Instance));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<EndedTurn> result = await service.EndTurnAsync(context, _queueId, _player1Id);

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        PlayerTurn player1Turn = await verifyContext.PlayerTurns.SingleAsync(t => t.TurnQueueId == _queueId && t.PlayerId == _player1Id);
        PlayerTurn openTurn = await verifyContext.PlayerTurns.SingleAsync(t => t.TurnQueueId == _queueId && t.EndedAt == null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.EqualTo(shouldEndTheTurn), () => string.Join("; ", result.Errors));
            Assert.That(step.Runs, Is.EqualTo(shouldEndTheTurn ? deadlocks + 1 : deadlocks));
            Assert.That(player1Turn.LastAllocatedSequence, Is.EqualTo(shouldEndTheTurn ? 1 : 0), "Only an attempt that lands should keep its work.");
            Assert.That(openTurn.PlayerId, Is.EqualTo(shouldEndTheTurn ? _player2Id : _player1Id));
        }
    }

    /// <summary>
    /// An end-of-Turn step that records its work, then loses a deadlock to a second connection for its first few runs.
    /// </summary>
    private sealed class DeadlockingStep(IDbContextFactory<AscendantEmpireContext> dbFactory, int firstPlayerId, int secondPlayerId, int deadlocks) : IEndCampaignTurnProcess
    {
        public int Runs { get; private set; }

        public string ItemName => "Deadlocking Step";

        public int ExecutionOrder => 1;

        public async Task<string> ProcessAsync(TurnPipelineContextData context)
        {
            Runs++;

            await RecordEndOfTurnWorkAsync(context, ServiceResultBase.Succeed());

            if (Runs > deadlocks)
            {
                return string.Empty;
            }

            await using AscendantEmpireContext rival = await dbFactory.CreateDbContextAsync();
            await using var rivalTransaction = await rival.Database.BeginTransactionAsync();

            // Makes SQL Server always pick the hand-over as the victim. EF has no equivalent.
            await rival.Database.ExecuteSqlRawAsync("SET DEADLOCK_PRIORITY HIGH");

            await LockPlayerAsync(context.SharedDbContext, firstPlayerId);
            await LockPlayerAsync(rival, secondPlayerId);

            Task rivalWaits = LockPlayerAsync(rival, firstPlayerId);

            try
            {
                await LockPlayerAsync(context.SharedDbContext, secondPlayerId);
            }
            finally
            {
                await rivalWaits;
            }

            return "The deadlock did not happen.";
        }

        private static Task<int> LockPlayerAsync(AscendantEmpireContext context, int playerId)
        {
            return context.Players
                .Where(player => player.Id == playerId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(player => player.RulerTitle, "Locked"));
        }
    }

    private async Task<ServiceResult<EndedTurn>> EndTurnThroughGateAsync(FirstWriteGate gate)
    {
        await using AscendantEmpireContext plainContext = await DbFactory.CreateDbContextAsync();

        DbContextOptions<AscendantEmpireContext> options = new DbContextOptionsBuilder<AscendantEmpireContext>()
            .UseSqlServer(plainContext.Database.GetConnectionString())
            .AddInterceptors(new FirstWriteInterceptor(gate))
            .Options;

        await using var context = new AscendantEmpireContext(options);

        return await _campaignRoundService.EndTurnAsync(context, _queueId, _player1Id);
    }

    /// <summary>
    /// Opens once the expected number of requests have reached it.
    /// </summary>
    private sealed class FirstWriteGate(int expectedArrivals)
    {
        private readonly TaskCompletionSource _everyoneArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;

        public Task ArriveAsync()
        {
            if (Interlocked.Increment(ref _arrivals) == expectedArrivals)
            {
                _everyoneArrived.SetResult();
            }

            return _everyoneArrived.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
    }

    private sealed class FirstWriteInterceptor(FirstWriteGate gate) : DbCommandInterceptor
    {
        private bool _hasArrived;

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (_hasArrived == false)
            {
                _hasArrived = true;
                await gate.ArriveAsync();
            }

            return result;
        }
    }

    // =========================================================================
    // StartGameAsync
    // =========================================================================

    [Test, Description("Starting a full Game moves it to InProgress, which is what the rest of the application treats as the Game being playable.")]
    public async Task ShouldMoveTheGameToInProgressWhenItStarts()
    {
        await ArrangeAwaitingPlayersAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _campaignRoundService.StartGameAsync(context, _gameId);

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        GamePlayStatus playStatus = verifyContext.GameIndex.First(g => g.Id == _gameId).PlayStatus;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(playStatus, Is.EqualTo(GamePlayStatus.InProgress));
        }
    }

    [Test, Description("Starting a Game opens the Round the setup left waiting rather than skipping past it, so play begins on Round 1.")]
    public async Task ShouldOpenTheFirstRoundWhenTheGameStarts()
    {
        await ArrangeAwaitingPlayersAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await _campaignRoundService.StartGameAsync(context, _gameId);

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        TurnQueue queue = verifyContext.TurnQueues.First(q => q.Id == _queueId);
        TurnQueueParticipant participant1 = verifyContext.TurnQueueParticipants.First(p => p.Id == _participant1Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(queue.CurrentRoundNumber, Is.EqualTo(1), "A Game starts on the Round its Queue was created with, not the one after it.");
            Assert.That(participant1.Status, Is.EqualTo(TurnQueueParticipantStatus.TakingTurn), "The first Player should be taking their Turn.");
        }
    }

    [Test, Description("A Game already under way is left exactly as it is, so two Players racing to claim the last slot cannot restart a Round somebody is playing.")]
    public async Task ShouldLeaveTheGameAloneWhenItHasAlreadyStarted()
    {
        await ArrangeAwaitingPlayersAsync();

        await using (AscendantEmpireContext startContext = await DbFactory.CreateDbContextAsync())
        {
            await _campaignRoundService.StartGameAsync(startContext, _gameId);
        }

        // Player 1 plays on: the Turn has moved to Player 2 by the time the second caller arrives.
        await using (AscendantEmpireContext playContext = await DbFactory.CreateDbContextAsync())
        {
            await playContext.TurnQueueParticipants
                .Where(p => p.Id == _participant1Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Status, TurnQueueParticipantStatus.TurnCompleted_Manual));
            await playContext.TurnQueueParticipants
                .Where(p => p.Id == _participant2Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Status, TurnQueueParticipantStatus.TakingTurn));
        }

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _campaignRoundService.StartGameAsync(context, _gameId);

        await using AscendantEmpireContext verifyContext = await DbFactory.CreateDbContextAsync();
        TurnQueueParticipant participant1 = verifyContext.TurnQueueParticipants.First(p => p.Id == _participant1Id);
        TurnQueueParticipant participant2 = verifyContext.TurnQueueParticipants.First(p => p.Id == _participant2Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, "A Game that is already going is not an error, just nothing left to do.");
            Assert.That(participant1.Status, Is.EqualTo(TurnQueueParticipantStatus.TurnCompleted_Manual), "Player 1 should still have finished their Turn.");
            Assert.That(participant2.Status, Is.EqualTo(TurnQueueParticipantStatus.TakingTurn), "Player 2's Turn should not have been taken away from them.");
        }
    }

    [Test, Description("A Game with no Campaign Turn Queue cannot start, because there is nothing to open a Round on and no way to say whose Turn it is.")]
    public async Task ShouldFailWhenThereIsNoCampaignTurnQueue()
    {
        await ArrangeAwaitingPlayersAsync();

        await using (AscendantEmpireContext arrangeContext = await DbFactory.CreateDbContextAsync())
        {
            await arrangeContext.TurnQueues
                .Where(q => q.Id == _queueId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(q => q.IsCompleted, true));
        }

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _campaignRoundService.StartGameAsync(context, _gameId);

        Assert.That(result.HasSucceeded, Is.False);
    }
}
