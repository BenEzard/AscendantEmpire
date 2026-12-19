using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartTurn;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="CommenceMutuallySpottedBattles"/>, which starts a Battle at the start of the attacker's Turn where opposing Forces on a tile have spotted each other.
/// </summary>
/// <remarks>
/// Who attacks is pinned in <c>MutualSpottingRulesTests</c>, and starting the Battle in <c>BattleEngagementServicePersistenceTests</c>; the engagement service is substituted here, and what is
/// tested is which tiles are found, who is handed over on each side, and the direction they are placed by.
/// </remarks>
[TestFixture]
internal class CommenceMutuallySpottedBattlesTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _ROUND = 3;
    private const int _PLAYER_TURN_ID = 50;
    private const int _PLAYER_ID = 1;
    private const int _ENEMY_PLAYER_ID = 2;

    private const int _MAP_WIDTH = 5;
    private const int _MAP_OFFSET = 1_000;

    private const int _OWN_FORCE_ID = 10;
    private const int _ENEMY_FORCE_ID = 20;

    /// <summary>The contested tile, (2, 2).</summary>
    private static readonly int _TILE_ID = TileId(2, 2);

    private IMediator _mediator = null!;
    private IBattleEngagementService _battleEngagementService = null!;
    private CommenceMutuallySpottedBattles _process = null!;

    [SetUp]
    public async Task SetUp()
    {
        _mediator = Substitute.For<IMediator>();

        _mediator.Send(Arg.Any<GetGameContextRequest>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<GameContext>>.Succeed([
                new GameContext
                {
                    GameId = _GAME_ID,
                    GameName = "Test Game",
                    NumberOfPlayers = 2,
                    MapWidth = _MAP_WIDTH,
                    MapHeight = _MAP_WIDTH,
                    CampaignMapOffsetId = _MAP_OFFSET,
                    HasHorizontalWrapping = false,
                    HasVerticalWrapping = false,
                    Players = []
                }
            ]));

        _battleEngagementService = Substitute.For<IBattleEngagementService>();

        _battleEngagementService.CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<int>.Succeed(1));

        _process = new CommenceMutuallySpottedBattles(
            DbFactory,
            _mediator,
            new SpottedForceReader(),
            new BattleEntryDirectionReader(),
            _battleEngagementService,
            NullLogger<CommenceMutuallySpottedBattles>.Instance);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignMaps.AddRange(Tile(1, 2), Tile(2, 2));

        await context.SaveChangesAsync();
    }

    private static int TileId(int x, int y)
    {
        return _MAP_OFFSET + x + (y * _MAP_WIDTH);
    }

    private static CampaignMap Tile(int x, int y)
    {
        return new CampaignMap
        {
            CampaignMapId = TileId(x, y),
            GameId = _GAME_ID,
            XCoord = x,
            YCoord = y,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Biome = null!,
            Geography = null!,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        };
    }

    private async Task AddForceAsync(int unitInstanceId, int playerId, int? tileId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.Add(new UnitInstance
        {
            Id = unitInstanceId,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapTileId = tileId ?? _TILE_ID,
            UnitTemplateId = 1,
            Name = "Warrior",
            InitialStrength = 100,
            HealthyCount = 100,
            InjuredCount = 0
        });

        await context.SaveChangesAsync();
    }

    private async Task SpotAsync(int byPlayerId, int unitInstanceId, int round)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerSpottedForces.Add(new PlayerSpottedForce
        {
            GameId = _GAME_ID,
            PlayerId = byPlayerId,
            UnitInstanceId = unitInstanceId,
            SpottedAtRound = round,
            SpottedOnPlayerTurnId = null,
            SpottedAtTurnSequence = 0
        });

        await context.SaveChangesAsync();
    }

    /// <summary>The enemy Force is spotted first, so it defends and the Player whose Turn it is attacks.</summary>
    private async Task GivenMutualSpottingWithThePlayerAttackingAsync()
    {
        await AddForceAsync(_OWN_FORCE_ID, _PLAYER_ID);
        await AddForceAsync(_ENEMY_FORCE_ID, _ENEMY_PLAYER_ID);
        await SpotAsync(_PLAYER_ID, _ENEMY_FORCE_ID, round: 1);
        await SpotAsync(_ENEMY_PLAYER_ID, _OWN_FORCE_ID, round: 2);
    }

    private async Task<string> ProcessAsync()
    {
        return await _process.ProcessAsync(new TurnPipelineContextData(TurnPipelineType.StartCampaignTurn, _GAME_ID, _PLAYER_ID, _ROUND) { PlayerTurnId = _PLAYER_TURN_ID });
    }

    private BattleEngagement ReceivedEngagement()
    {
        return (BattleEngagement)_battleEngagementService.ReceivedCalls().Single().GetArguments()[1]!;
    }

    [Test, Description("Mutual spotting starts a battle at the attacker's Turn: every Force of the Player on the tile attacks and every other Force defends, spotted or not.")]
    public async Task ShouldCommenceABattleWithEveryForceOnTheTileAsync()
    {
        const int ownSecondForceId = 11;
        const int hiddenEnemyForceId = 21;

        await GivenMutualSpottingWithThePlayerAttackingAsync();
        await AddForceAsync(ownSecondForceId, _PLAYER_ID);
        await AddForceAsync(hiddenEnemyForceId, _ENEMY_PLAYER_ID);

        string error = await ProcessAsync();

        BattleEngagement engagement = ReceivedEngagement();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Empty);
            Assert.That(engagement.CampaignMapTileId, Is.EqualTo(_TILE_ID));
            Assert.That(engagement.Attackers.Select(attacker => attacker.Id), Is.EquivalentTo(new[] { _OWN_FORCE_ID, ownSecondForceId }));
            Assert.That(engagement.Defenders.Select(defender => defender.Id), Is.EquivalentTo(new[] { _ENEMY_FORCE_ID, hiddenEnemyForceId }));
            Assert.That(engagement.RoundNumber, Is.EqualTo(_ROUND));
            Assert.That(engagement.PlayerTurnId, Is.EqualTo(_PLAYER_TURN_ID), "Recorded against the attacker's own Turn.");
        }
    }

    [Test, Description("The attacker is placed by the step that brought the attacking Force onto the tile, as a step's attack would be.")]
    public async Task ShouldPlaceTheAttackerByItsStepOntoTheTileAsync()
    {
        await GivenMutualSpottingWithThePlayerAttackingAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.MovementHistory.Add(new MovementHistory
            {
                GameId = _GAME_ID,
                UnitInstanceId = _OWN_FORCE_ID,
                PlayerId = _PLAYER_ID,
                UnitTemplateId = 1,
                EventType = ForceHistoryEventType.Moved,
                FromCampaignMapTileId = TileId(1, 2),
                CampaignMapTileId = _TILE_ID,
                PlayerTurnId = 40,
                TurnSequence = 2
            });

            await context.SaveChangesAsync();
        }

        await ProcessAsync();

        Assert.That(ReceivedEngagement().StepDirection, Is.EqualTo(MoveDirection.East), "It stepped from (1, 2) to (2, 2).");
    }

    [Test, Description("A Force that never stepped onto the tile, having been created there, is placed as if it came from the south, facing North.")]
    public async Task ShouldPlaceAnAttackerWithNoStepFacingNorthAsync()
    {
        await GivenMutualSpottingWithThePlayerAttackingAsync();

        await ProcessAsync();

        Assert.That(ReceivedEngagement().StepDirection, Is.EqualTo(MoveDirection.North));
    }

    [Test, Description("The Force spotted first defends, so when it is the Player's own the battle waits for the enemy's Turn.")]
    public async Task ShouldNotCommenceWhenThePlayerWouldDefendAsync()
    {
        await AddForceAsync(_OWN_FORCE_ID, _PLAYER_ID);
        await AddForceAsync(_ENEMY_FORCE_ID, _ENEMY_PLAYER_ID);
        await SpotAsync(_ENEMY_PLAYER_ID, _OWN_FORCE_ID, round: 1);
        await SpotAsync(_PLAYER_ID, _ENEMY_FORCE_ID, round: 2);

        await ProcessAsync();

        await _battleEngagementService.DidNotReceive().CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>());
    }

    [Test, Description("A one-sided spotting starts nothing on its own; the spotter's Player decides whether to attack.")]
    public async Task ShouldNotCommenceOnAOneSidedSpottingAsync()
    {
        await AddForceAsync(_OWN_FORCE_ID, _PLAYER_ID);
        await AddForceAsync(_ENEMY_FORCE_ID, _ENEMY_PLAYER_ID);
        await SpotAsync(_PLAYER_ID, _ENEMY_FORCE_ID, round: 1);

        await ProcessAsync();

        await _battleEngagementService.DidNotReceive().CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>());
    }

    [Test, Description("A tile with a battle already under way holds that battle alone, so no second one is started there.")]
    public async Task ShouldNotCommenceOnATileWithABattleUnderWayAsync()
    {
        await GivenMutualSpottingWithThePlayerAttackingAsync();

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

        await ProcessAsync();

        await _battleEngagementService.DidNotReceive().CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>());
    }

    [Test, Description("A battle that cannot be started must not stop the Player taking their Turn; it is tried again next Turn.")]
    public async Task ShouldNotFailThePipelineWhenTheBattleCannotBeStartedAsync()
    {
        await GivenMutualSpottingWithThePlayerAttackingAsync();

        _battleEngagementService.CommenceAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<BattleEngagement>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<int>.Fail("The battlefield could not be prepared."));

        string error = await ProcessAsync();

        Assert.That(error, Is.Empty);
    }

    [Test, Description("Battles begin before the sentries report, supply is reckoned or movement is handed out, so those see the Forces already in battle.")]
    public void ShouldRunFirstInTheStartOfTurnPipeline()
    {
        Assert.That(_process.ExecutionOrder, Is.LessThan((int)StartCampaignTurnProcessOrder.AlertSentries));
    }
}
