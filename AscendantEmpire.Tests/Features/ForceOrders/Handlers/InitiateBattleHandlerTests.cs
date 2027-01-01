using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.ForceOrders.InitiateBattle;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="InitiateBattleHandler"/>: who it lets attack, whom it attacks, and what it refuses.
/// </summary>
/// <remarks>
/// Starting the Battle is pinned in <c>BattleEngagementServicePersistenceTests</c>; the engagement service is substituted here.
/// </remarks>
[TestFixture]
internal class InitiateBattleHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _ENEMY_PLAYER_ID = 2;
    private const int _ROUND = 3;
    private const int _PLAYER_TURN_ID = 50;
    private const int _TILE_ID = 112;
    private const int _OTHER_TILE_ID = 113;
    private const int _BATTLE_ID = 7;
    private const int _OWN_FORCE_ID = 10;
    private const int _OWN_SECOND_FORCE_ID = 11;
    private const int _ENEMY_FORCE_ID = 20;

    private IOwnCampaignTurnService _ownCampaignTurnService = null!;
    private IBattleEngagementService _battleEngagementService = null!;
    private InitiateBattleHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        IMediator mediator = Substitute.For<IMediator>();

        mediator.Send(Arg.Any<GetGameContextRequest>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<GameContext>>.Succeed([
                new GameContext
                {
                    GameId = _GAME_ID,
                    GameName = "Test Game",
                    NumberOfPlayers = 2,
                    MapWidth = 5,
                    MapHeight = 5,
                    CampaignMapOffsetId = 0,
                    HasHorizontalWrapping = false,
                    HasVerticalWrapping = false,
                    Players = []
                }
            ]));

        _ownCampaignTurnService = Substitute.For<IOwnCampaignTurnService>();

        _ownCampaignTurnService.GetOwnCampaignTurnAsync(_GAME_ID, _PLAYER_ID, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<OwnCampaignTurn>.Succeed(new OwnCampaignTurn(_PLAYER_TURN_ID, _ROUND)));

        _battleEngagementService = Substitute.For<IBattleEngagementService>();

        _battleEngagementService.CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<int>.Succeed(_BATTLE_ID));

        _handler = new InitiateBattleHandler(
            NullLogger<InitiateBattleHandler>.Instance,
            DbFactory,
            mediator,
            _ownCampaignTurnService,
            new SpottedForceReader(),
            new BattleEntryDirectionReader(),
            _battleEngagementService);
    }

    private async Task AddForceAsync(int unitInstanceId, int playerId, int tileId = _TILE_ID, int? battleId = null, int? buildingStructureInstanceId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.Add(TestUnits.WithCommand(new UnitInstance
        {
            Id = unitInstanceId,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapTileId = tileId,
            BattleId = battleId,
            BuildingStructureInstanceId = buildingStructureInstanceId,
            UnitTemplateId = 1,
            Name = "Warrior",
            InitialStrength = 100,
            HealthyCount = 100,
            InjuredCount = 0
        }));

        await context.SaveChangesAsync();
    }

    private async Task SpotAsync(int byPlayerId, int unitInstanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _GAME_ID, PlayerId = byPlayerId, CommandId = TestUnits.OwnCommandIdOf(unitInstanceId), SpottedAtRound = 1 });

        await context.SaveChangesAsync();
    }

    private async Task GivenASpottedEnemyOnTheTileAsync()
    {
        await AddForceAsync(_OWN_FORCE_ID, _PLAYER_ID);
        await AddForceAsync(_ENEMY_FORCE_ID, _ENEMY_PLAYER_ID);
        await SpotAsync(_PLAYER_ID, _ENEMY_FORCE_ID);
    }

    private async Task<ServiceResult<InitiateBattleResult>> AttackWithAsync(params int[] unitInstanceIds)
    {
        return await _handler.Handle(new InitiateBattleRequest(_GAME_ID, _PLAYER_ID, unitInstanceIds), CancellationToken.None);
    }

    private BattleEngagement ReceivedEngagement()
    {
        return (BattleEngagement)_battleEngagementService.ReceivedCalls().Single().GetArguments()[1]!;
    }

    private void AssertRefused(ServiceResult<InitiateBattleResult> result)
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(_battleEngagementService.ReceivedCalls(), Is.Empty);
        }
    }

    [Test, Description("One spotted enemy is enough to attack, and every enemy on the tile then defends, so a hidden Force is drawn into the battle too.")]
    public async Task ShouldStartABattleWithEveryEnemyOnTheTileDefendingAsync()
    {
        const int thirdPlayerId = 3;
        const int hiddenEnemyForceId = 21;
        const int hiddenThirdPlayerForceId = 22;
        const int enemyElsewhereId = 23;

        await GivenASpottedEnemyOnTheTileAsync();
        await AddForceAsync(hiddenEnemyForceId, _ENEMY_PLAYER_ID);
        await AddForceAsync(hiddenThirdPlayerForceId, thirdPlayerId);
        await AddForceAsync(enemyElsewhereId, _ENEMY_PLAYER_ID, _OTHER_TILE_ID);

        ServiceResult<InitiateBattleResult> result = await AttackWithAsync(_OWN_FORCE_ID);

        BattleEngagement engagement = ReceivedEngagement();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(result.SuccessValue!.BattleId, Is.EqualTo(_BATTLE_ID));
            Assert.That(result.SuccessValue.CampaignMapTileId, Is.EqualTo(_TILE_ID));
            Assert.That(engagement.Defenders.Select(defender => defender.Id), Is.EquivalentTo(new[] { _ENEMY_FORCE_ID, hiddenEnemyForceId, hiddenThirdPlayerForceId }));
            Assert.That(engagement.CampaignMapTileId, Is.EqualTo(_TILE_ID));
            Assert.That(engagement.RoundNumber, Is.EqualTo(_ROUND));
            Assert.That(engagement.PlayerTurnId, Is.EqualTo(_PLAYER_TURN_ID));
            Assert.That(engagement.StepDirectionsByAttackerId[_OWN_FORCE_ID], Is.EqualTo(MoveDirection.North), "The Force has no recorded step onto the tile.");
        }
    }

    [Test, Description("One order covers the whole selection, so every Force in it attacks and one left out of it does not.")]
    public async Task ShouldAttackWithEveryRequestedForceAsync()
    {
        const int unselectedForceId = 12;

        await GivenASpottedEnemyOnTheTileAsync();
        await AddForceAsync(_OWN_SECOND_FORCE_ID, _PLAYER_ID);
        await AddForceAsync(unselectedForceId, _PLAYER_ID);

        await AttackWithAsync(_OWN_FORCE_ID, _OWN_SECOND_FORCE_ID, _OWN_FORCE_ID);

        Assert.That(ReceivedEngagement().Attackers.Select(attacker => attacker.Id), Is.EquivalentTo(new[] { _OWN_FORCE_ID, _OWN_SECOND_FORCE_ID }));
    }

    [Test, Description("Being spotted back does not take the choice away.")]
    public async Task ShouldStartABattleWhenTheEnemyHasAlsoSpottedTheAttackerAsync()
    {
        await GivenASpottedEnemyOnTheTileAsync();
        await SpotAsync(_ENEMY_PLAYER_ID, _OWN_FORCE_ID);

        ServiceResult<InitiateBattleResult> result = await AttackWithAsync(_OWN_FORCE_ID);

        Assert.That(result.HasSucceeded, Is.True);
    }

    [Test, Description("A hidden enemy is refused in exactly the words an empty tile is, or the refusal would give it away.")]
    public async Task ShouldRefuseAHiddenEnemyExactlyAsAnEmptyTileAsync()
    {
        await AddForceAsync(_OWN_FORCE_ID, _PLAYER_ID);

        ServiceResult<InitiateBattleResult> emptyTileResult = await AttackWithAsync(_OWN_FORCE_ID);

        await AddForceAsync(_ENEMY_FORCE_ID, _ENEMY_PLAYER_ID);

        ServiceResult<InitiateBattleResult> hiddenEnemyResult = await AttackWithAsync(_OWN_FORCE_ID);

        AssertRefused(hiddenEnemyResult);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(hiddenEnemyResult.Errors, Is.EqualTo(emptyTileResult.Errors));
            Assert.That(hiddenEnemyResult.StatusCode, Is.EqualTo(emptyTileResult.StatusCode));
        }
    }

    [Test, Description("A battle is fought over one tile, so Forces on two of them cannot start it together.")]
    public async Task ShouldRefuseForcesOnDifferentTilesAsync()
    {
        await GivenASpottedEnemyOnTheTileAsync();
        await AddForceAsync(_OWN_SECOND_FORCE_ID, _PLAYER_ID, _OTHER_TILE_ID);

        AssertRefused(await AttackWithAsync(_OWN_FORCE_ID, _OWN_SECOND_FORCE_ID));
    }

    [Test, Description("A builder takes no orders until it finishes or abandons the work.")]
    public async Task ShouldRefuseAForceThatIsBuildingAsync()
    {
        await GivenASpottedEnemyOnTheTileAsync();
        await AddForceAsync(_OWN_SECOND_FORCE_ID, _PLAYER_ID, buildingStructureInstanceId: 40);

        AssertRefused(await AttackWithAsync(_OWN_SECOND_FORCE_ID));
    }

    [Test, Description("A Force already placed on a battle map must not be placed on it a second time.")]
    public async Task ShouldRefuseAForceAlreadyInBattleAsync()
    {
        await GivenASpottedEnemyOnTheTileAsync();
        await AddForceAsync(_OWN_SECOND_FORCE_ID, _PLAYER_ID, battleId: 42);

        AssertRefused(await AttackWithAsync(_OWN_SECOND_FORCE_ID));
    }

    [Test, Description("A tile holds one battle at a time.")]
    public async Task ShouldRefuseWhileABattleIsUnderWayOnTheTileAsync()
    {
        await GivenASpottedEnemyOnTheTileAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Battles.Add(new Battle
            {
                GameId = _GAME_ID,
                CampaignMapTileId = _TILE_ID,
                CommencedAtRoundNumber = 1,
                ConcludedAtRoundNumber = null,
                OriginalTileStatus = TileOwnershipStatus.Unclaimed,
                RowVersion = []
            });

            await context.SaveChangesAsync();
        }

        AssertRefused(await AttackWithAsync(_OWN_FORCE_ID));
    }

    [Test, Description("Nobody orders another Player's Force into battle.")]
    public async Task ShouldRefuseAnotherPlayersForceAsync()
    {
        await GivenASpottedEnemyOnTheTileAsync();

        ServiceResult<InitiateBattleResult> result = await AttackWithAsync(_ENEMY_FORCE_ID);

        AssertRefused(result);
        Assert.That(result.StatusCode, Is.EqualTo(ServiceResult<InitiateBattleResult>.Forbidden(string.Empty).StatusCode));
    }

    [Test, Description("Attacking is an order, so it waits for the Player's own Turn.")]
    public async Task ShouldRefuseOutsideThePlayersOwnTurnAsync()
    {
        await GivenASpottedEnemyOnTheTileAsync();

        _ownCampaignTurnService.GetOwnCampaignTurnAsync(_GAME_ID, _PLAYER_ID, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<OwnCampaignTurn>.Forbidden("Not your turn."));

        ServiceResult<InitiateBattleResult> result = await AttackWithAsync(_OWN_FORCE_ID);

        AssertRefused(result);
        Assert.That(result.Errors, Does.Contain("Not your turn."));
    }
}
