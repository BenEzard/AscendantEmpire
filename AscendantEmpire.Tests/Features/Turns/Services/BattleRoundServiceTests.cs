using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.EndRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.EndTurn;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartRound;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartTurn;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Turns.Services;

/// <summary>
/// Tests for <see cref="BattleRoundService"/>: opening a Round on a Battle's lane, handing the Turn on, and rolling into the next Round.
/// </summary>
/// <remarks>
/// On the containerised tier, because every write is <c>ExecuteUpdateAsync</c>. The Battle and its lane are commenced through the real <see cref="BattleLifecycleWriter"/>, so the lane is the one
/// play builds: Round 1, the attacker at turn order 1, everybody Pending.
/// </remarks>
[TestFixture]
internal class BattleRoundServiceTests : GameSqlServerTestBase
{
    private int _attackingPlayerId;
    private int _defendingPlayerId;
    private int _laneId;

    private BattleRoundService _battleRoundService = null!;

    /// <summary>
    /// The real service with the battle processes that are registered in play.
    /// </summary>
    internal static BattleRoundService CreateService(IDbContextFactory<AscendantEmpireContext> dbFactory, params IEndBattleTurnProcess[] endTurnProcesses)
    {
        return new BattleRoundService(
            NullLogger<BattleRoundService>.Instance,
            new PlayerTurnService(NullLogger<PlayerTurnService>.Instance, dbFactory),
            new TurnServicePipeline<IStartBattleRoundProcess>(
                [new ReplenishBattleMovement(NullLogger<ReplenishBattleMovement>.Instance)],
                NullLogger<TurnServicePipeline<IStartBattleRoundProcess>>.Instance),
            EmptyPipeline<IEndBattleRoundProcess>(),
            EmptyPipeline<IStartBattleTurnProcess>(),
            new TurnServicePipeline<IEndBattleTurnProcess>(endTurnProcesses, NullLogger<TurnServicePipeline<IEndBattleTurnProcess>>.Instance));
    }

    /// <summary>
    /// Stands in for a second request that ends the same Turn after the first has read it but before the first has closed it.
    /// </summary>
    private sealed class EndTheTurnFirst(Func<Task> endTurnAsync) : IEndBattleTurnProcess
    {
        public string ItemName => "End The Turn First";
        public int ExecutionOrder => 1;

        public async Task<string> ProcessAsync(TurnPipelineContextData context)
        {
            await endTurnAsync();

            return string.Empty;
        }
    }

    private static TurnServicePipeline<TProcess> EmptyPipeline<TProcess>()
        where TProcess : IPipelineProcess
    {
        return new TurnServicePipeline<TProcess>([], NullLogger<TurnServicePipeline<TProcess>>.Instance);
    }

    [SetUp]
    public async Task SetUpBattleAsync()
    {
        await SeedGameAsync(mapWidth: 4, mapHeight: 4, numberOfPlayers: 2);

        ServiceResult<int> setupResult = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Battle Round Game", NumberOfPlayers: 2, BattleMapSize: 50, GenerationSeed: null),
            CancellationToken.None);

        Assert.That(setupResult.HasSucceeded, Is.True, () => string.Join("; ", setupResult.Errors));

        int gameId = setupResult.SuccessValue;
        int campaignTurnId = await OpenFirstPlayerTurnAsync(gameId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int[] playerIds = await context.Players.Where(p => p.GameId == gameId).OrderBy(p => p.Id).Select(p => p.Id).ToArrayAsync();
        _attackingPlayerId = playerIds[0];
        _defendingPlayerId = playerIds[1];

        DateTimeOffset now = DateTimeOffset.UtcNow;

        var battle = new Battle
        {
            GameId = gameId,
            CampaignMapTileId = await context.CampaignMaps.Where(t => t.GameId == gameId).OrderBy(t => t.CampaignMapId).Select(t => t.CampaignMapId).FirstAsync(),
            CommencedAtRoundNumber = 1,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = [],
            BattleParticipants =
            [
                .. new[] { _attackingPlayerId, _defendingPlayerId }.Select(playerId => new BattleParticipant
                {
                    PlayerId = playerId,
                    JoinedAtRoundNumber = 1,
                    IsStillInBattle = true,
                    ExitReason = BattleExitReason.NotApplicable,
                    RowVersion = []
                })
            ]
        };

        var writer = new BattleLifecycleWriter(NullLogger<BattleLifecycleWriter>.Instance, new PlayerTurnService(NullLogger<PlayerTurnService>.Instance, DbFactory));
        ServiceResultBase commenceResult = await writer.CommenceAsync(context, battle, campaignTurnId);

        Assert.That(commenceResult.HasSucceeded, Is.True, () => string.Join("; ", commenceResult.Errors));

        _laneId = await context.TurnQueues.Where(q => q.BattleId == battle.Id).Select(q => q.Id).SingleAsync();
        _battleRoundService = CreateService(DbFactory);
    }

    private async Task StartFirstRoundAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _battleRoundService.StartRoundAsync(context, _laneId, roundNumber: 1);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
    }

    private async Task<ServiceResultBase> EndTurnAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await _battleRoundService.EndTurnAsync(context, _laneId, playerId);
    }

    private async Task<Dictionary<int, TurnQueueParticipantStatus>> StatusByPlayerAsync(AscendantEmpireContext verify)
    {
        return await verify.TurnQueueParticipants.Where(p => p.TurnQueueId == _laneId).ToDictionaryAsync(p => p.PlayerId, p => p.Status);
    }

    [Test, Description("Opening the first battle Round gives the attacker an open Turn on the Battle's own lane, with no Turn timer, while the defender waits.")]
    public async Task ShouldOpenTheAttackersTurnWhenTheFirstRoundOpensAsync()
    {
        await StartFirstRoundAsync();

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Dictionary<int, TurnQueueParticipantStatus> statuses = await StatusByPlayerAsync(verify);
        TurnQueue lane = await verify.TurnQueues.SingleAsync(q => q.Id == _laneId);
        PlayerTurn openTurn = await verify.PlayerTurns.SingleAsync(t => t.TurnQueueId == _laneId && t.EndedAt == null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(statuses[_attackingPlayerId], Is.EqualTo(TurnQueueParticipantStatus.TakingTurn));
            Assert.That(statuses[_defendingPlayerId], Is.EqualTo(TurnQueueParticipantStatus.Pending));
            Assert.That((openTurn.PlayerId, openTurn.RoundNumber), Is.EqualTo((_attackingPlayerId, 1)));
            Assert.That(lane.CurrentTurnStartAt, Is.Not.Null);
            Assert.That(lane.CurrentScheduledTurnEndAt, Is.Null, "Battle Turns have no timer yet.");
        }
    }

    [Test, Description("Ending a battle Turn mid-Round closes it and opens the next Player's, so the lane always has exactly one Player taking a Turn.")]
    public async Task ShouldHandTheTurnToTheNextPlayerMidRoundAsync()
    {
        await StartFirstRoundAsync();

        ServiceResultBase result = await EndTurnAsync(_attackingPlayerId);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Dictionary<int, TurnQueueParticipantStatus> statuses = await StatusByPlayerAsync(verify);
        List<PlayerTurn> turns = await verify.PlayerTurns.Where(t => t.TurnQueueId == _laneId).OrderBy(t => t.Id).ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(statuses[_attackingPlayerId], Is.EqualTo(TurnQueueParticipantStatus.TurnCompleted_Manual));
            Assert.That(statuses[_defendingPlayerId], Is.EqualTo(TurnQueueParticipantStatus.TakingTurn));
            Assert.That(turns.Select(t => (t.PlayerId, t.RoundNumber, IsOpen: t.EndedAt == null)), Is.EqualTo(new[] { (_attackingPlayerId, 1, false), (_defendingPlayerId, 1, true) }));
        }
    }

    [Test, Description("Ending the last battle Turn of a Round opens the next Round and hands it to the attacker again, so a Battle carries on until something concludes it.")]
    public async Task ShouldRollIntoTheNextRoundAfterTheLastTurnAsync()
    {
        await StartFirstRoundAsync();
        await EndTurnAsync(_attackingPlayerId);

        ServiceResultBase result = await EndTurnAsync(_defendingPlayerId);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Dictionary<int, TurnQueueParticipantStatus> statuses = await StatusByPlayerAsync(verify);
        TurnQueue lane = await verify.TurnQueues.SingleAsync(q => q.Id == _laneId);
        PlayerTurn openTurn = await verify.PlayerTurns.SingleAsync(t => t.TurnQueueId == _laneId && t.EndedAt == null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(lane.CurrentRoundNumber, Is.EqualTo(2));
            Assert.That(statuses[_attackingPlayerId], Is.EqualTo(TurnQueueParticipantStatus.TakingTurn));
            Assert.That(statuses[_defendingPlayerId], Is.EqualTo(TurnQueueParticipantStatus.Pending));
            Assert.That((openTurn.PlayerId, openTurn.RoundNumber), Is.EqualTo((_attackingPlayerId, 2)));
        }
    }

    [Test, Description("Two overlapping requests to end one battle Turn hand play on once, so the next Player is not skipped by the second.")]
    public async Task ShouldRefuseASecondEndOfTheSameTurnAsync()
    {
        await StartFirstRoundAsync();

        BattleRoundService slowerService = CreateService(DbFactory, new EndTheTurnFirst(() => EndTurnAsync(_attackingPlayerId)));

        ServiceResultBase result;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            result = await slowerService.EndTurnAsync(context, _laneId, _attackingPlayerId);
        }

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Dictionary<int, TurnQueueParticipantStatus> statuses = await StatusByPlayerAsync(verify);
        TurnQueue lane = await verify.TurnQueues.SingleAsync(q => q.Id == _laneId);
        PlayerTurn openTurn = await verify.PlayerTurns.SingleAsync(t => t.TurnQueueId == _laneId && t.EndedAt == null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(lane.CurrentRoundNumber, Is.EqualTo(1));
            Assert.That(statuses[_defendingPlayerId], Is.EqualTo(TurnQueueParticipantStatus.TakingTurn));
            Assert.That(openTurn.PlayerId, Is.EqualTo(_defendingPlayerId));
        }
    }

    [Test, Description("A Player cannot end somebody else's battle Turn, and the refusal changes nothing on the lane.")]
    public async Task ShouldRefuseToEndAnotherPlayersTurnAsync()
    {
        await StartFirstRoundAsync();

        ServiceResultBase result = await EndTurnAsync(_defendingPlayerId);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        Dictionary<int, TurnQueueParticipantStatus> statuses = await StatusByPlayerAsync(verify);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(statuses[_attackingPlayerId], Is.EqualTo(TurnQueueParticipantStatus.TakingTurn));
            Assert.That(statuses[_defendingPlayerId], Is.EqualTo(TurnQueueParticipantStatus.Pending));
        }
    }
}
