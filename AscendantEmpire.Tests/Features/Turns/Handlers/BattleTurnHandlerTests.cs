using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Turns.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.Turns.GetCurrentBattleTurn;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Turns;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Turns.Handlers;

/// <summary>
/// Tests for reading and ending a Battle's current Turn.
/// </summary>
/// <remarks>
/// In-memory, with <see cref="IBattleRoundService"/> substituted: the hand-over itself is covered against SQL Server by <c>BattleRoundServiceTests</c>.
/// </remarks>
[TestFixture]
internal class BattleTurnHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _ATTACKER_ID = 1;
    private const int _DEFENDER_ID = 2;
    private const int _OUTSIDER_ID = 3;
    private const int _TEMPLATE_ID = 5;
    private const int _BATTLE_ID = 10;
    private const int _OTHER_BATTLE_ID = 11;
    private const int _TILE_ID = 40;
    private const int _OTHER_TILE_ID = 41;
    private const int _FORCE_ID = 7;
    private const int _OTHER_FORCE_ID = 8;
    private const long _FULL_MOVEMENT = 3_000;

    private IBattleRoundService _battleRoundService = null!;

    [SetUp]
    public async Task SetUpBattlesAsync()
    {
        _battleRoundService = Substitute.For<IBattleRoundService>();
        _battleRoundService
            .EndTurnAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<EndedTurn>.Succeed(new EndedTurn(RoundEnded: false)));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Players.AddRange(NewPlayer(_ATTACKER_ID), NewPlayer(_DEFENDER_ID), NewPlayer(_OUTSIDER_ID));
        context.UnitTemplates.Add(new UnitTemplate { Id = _TEMPLATE_ID, DisplayName = "Settler", MapImagePath = "settler.png", BodyComponentId = 1 });
        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = _TEMPLATE_ID,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = 1,
            BattlefieldMovementPoints = _FULL_MOVEMENT
        });

        // The attacker holds the Turn on both Battles, so only the battle filter can tell their Forces apart.
        context.CampaignMaps.AddRange(NewTile(_TILE_ID), NewTile(_OTHER_TILE_ID));
        context.TurnQueues.AddRange(NewLane(_BATTLE_ID, _TILE_ID), NewLane(_OTHER_BATTLE_ID, _OTHER_TILE_ID));

        await context.SaveChangesAsync();
    }

    [TestCase(null, "An Unknown People", Description = "Fighting a stranger does not introduce them, so their name stays hidden.")]
    [TestCase(2, "Faction 1", Description = "Somebody the Player has met is named.")]
    public async Task ShouldNameTheTurnTakerOnlyOnceMetAsync(int? firstContactRound, string expectedName)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.PlayerRelationships.Add(new PlayerRelationship { GameId = _GAME_ID, PlayerId = _DEFENDER_ID, OtherPlayerId = _ATTACKER_ID, FirstContactRound = firstContactRound });
            await context.SaveChangesAsync();
        }

        ServiceResult<CurrentBattleTurn> result = await GetTurnAsync(_DEFENDER_ID);

        Assert.That(result.SuccessValue, Is.EqualTo(new CurrentBattleTurn
        {
            BattleId = _BATTLE_ID,
            PlayerId = _ATTACKER_ID,
            FactionName = expectedName,
            TurnOrder = 1,
            RoundNumber = 4,
            IsYourTurn = false
        }));
    }

    [Test, Description("The Player taking the Turn is told it is theirs, under their own name, though nothing records them as having met themselves.")]
    public async Task ShouldTellThePlayerItIsTheirTurnAsync()
    {
        ServiceResult<CurrentBattleTurn> result = await GetTurnAsync(_ATTACKER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue?.IsYourTurn, Is.True);
            Assert.That(result.SuccessValue?.FactionName, Is.EqualTo("Faction 1"));
        }
    }

    [Test, Description("A Player outside the Battle gets the same answer as for one that does not exist, and cannot end its Turn.")]
    public async Task ShouldHideTheBattleFromAnOutsiderAsync()
    {
        ServiceResult<CurrentBattleTurn> readResult = await GetTurnAsync(_OUTSIDER_ID);
        ServiceResult<EndBattleTurnOutcome> endResult = await EndTurnAsync(_OUTSIDER_ID, force: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(readResult.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
            Assert.That(endResult.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
        }

        await AssertTurnNotEndedAsync();
    }

    [Test, Description("Forces that can still move on this Battle are reported without ending the Turn, and those on another Battle are not mentioned.")]
    public async Task ShouldReportOnlyThisBattlesForcesAndKeepTheTurnAsync()
    {
        await AddForceAsync(_FORCE_ID, _BATTLE_ID);
        await AddForceAsync(_OTHER_FORCE_ID, _OTHER_BATTLE_ID);

        ServiceResult<EndBattleTurnOutcome> result = await EndTurnAsync(_ATTACKER_ID, force: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue?.TurnEnded, Is.False);
            Assert.That(result.SuccessValue?.PossibleActions.Select(action => action.Id), Is.EqualTo(new[] { TestUnits.OwnCommandIdOf(_FORCE_ID) }));
        }

        await AssertTurnNotEndedAsync();
    }

    [Test, Description("The Player is told how many Units can still move, so a Unit in two pieces counts once.")]
    public async Task ShouldPromptOnceForADividedUnitAsync()
    {
        await AddForceAsync(_FORCE_ID, _BATTLE_ID, pieceCount: 2);

        ServiceResult<EndBattleTurnOutcome> result = await EndTurnAsync(_ATTACKER_ID, force: false);

        Assert.That(result.SuccessValue?.PossibleActions.Select(action => action.Id), Is.EqualTo(new[] { TestUnits.OwnCommandIdOf(_FORCE_ID) }));
    }

    [TestCase(_BATTLE_ID, true, Description = "Forcing ends the Turn even though a Force here could still move.")]
    [TestCase(_OTHER_BATTLE_ID, false, Description = "A Force left to move on another Battle does not hold this Turn open.")]
    public async Task ShouldEndTheTurnOnThisBattlesLaneAsync(int forceBattleId, bool force)
    {
        await AddForceAsync(_FORCE_ID, forceBattleId);

        ServiceResult<EndBattleTurnOutcome> result = await EndTurnAsync(_ATTACKER_ID, force);

        Assert.That(result.SuccessValue?.TurnEnded, Is.True);

        await _battleRoundService.Received(1).EndTurnAsync(Arg.Any<AscendantEmpireContext>(), _BATTLE_ID, _ATTACKER_ID, Arg.Any<CancellationToken>());
    }

    [Test, Description("A refusal from the round service reaches the caller as a failure, not as a Turn that ended.")]
    public async Task ShouldPassOnARefusalToEndTheTurnAsync()
    {
        _battleRoundService
            .EndTurnAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<EndedTurn>.Fail("Not your Turn."));

        ServiceResult<EndBattleTurnOutcome> result = await EndTurnAsync(_DEFENDER_ID, force: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Is.EqualTo(new[] { "Not your Turn." }));
        }
    }

    private Task<ServiceResult<CurrentBattleTurn>> GetTurnAsync(int playerId)
    {
        return new GetCurrentBattleTurnHandler(DbFactory, new PlayerRelationshipReader())
            .Handle(new GetCurrentBattleTurnRequest(_GAME_ID, playerId, _BATTLE_ID), CancellationToken.None);
    }

    private Task<ServiceResult<EndBattleTurnOutcome>> EndTurnAsync(int playerId, bool force)
    {
        return new EndBattleTurnHandler(DbFactory, _battleRoundService).Handle(new EndBattleTurnRequest(_GAME_ID, playerId, _BATTLE_ID, force), CancellationToken.None);
    }

    private async Task AssertTurnNotEndedAsync()
    {
        await _battleRoundService.DidNotReceive().EndTurnAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Adds a deployed Unit with all its movement, in equal pieces.</summary>
    private async Task AddForceAsync(int id, int battleId, int pieceCount = 1)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.Add(TestUnits.WithCommand(new UnitInstance
        {
            Id = id,
            GameId = _GAME_ID,
            PlayerId = _ATTACKER_ID,
            CampaignMapTileId = battleId == _BATTLE_ID ? _TILE_ID : _OTHER_TILE_ID,
            BattleId = battleId,
            UnitTemplateId = _TEMPLATE_ID,
            Name = "Alpha",
            InitialStrength = 100,
            HealthyCount = 100
        }));

        context.BattleUnits.AddRange(Enumerable.Range(0, pieceCount).Select(index => new BattleUnit
        {
            BattleId = battleId,
            UnitInstanceId = id,
            BattleGroupNumber = index,
            BattleMapTileId = 900 + index,
            Size = 100 / pieceCount,
            HealthyCount = 100 / pieceCount,
            BattleMovementRemaining = _FULL_MOVEMENT
        }));

        await context.SaveChangesAsync();
    }

    private static Player NewPlayer(int id)
    {
        return new Player
        {
            Id = id,
            GameId = _GAME_ID,
            UserId = null,
            RulerTitle = "King",
            RulerName = $"Player {id}",
            FactionName = $"Faction {id}",
            PeopleName = "People",
            Demonym = "Person",
            Language = "Language",
            RulerPortraitPath = "/portraits/01_western_king.png",
            Status = PlayerStatus.Active
        };
    }

    private static CampaignMap NewTile(int id)
    {
        return new CampaignMap
        {
            CampaignMapId = id,
            GameId = _GAME_ID,
            XCoord = id,
            YCoord = 4,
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

    /// <summary>A Battle in its fourth Round with the attacker taking their Turn. Its lane shares its id.</summary>
    private static TurnQueue NewLane(int battleId, int tileId)
    {
        return new TurnQueue
        {
            Id = battleId,
            GameId = _GAME_ID,
            QueueType = TurnQueueType.Battle,
            CurrentRoundNumber = 4,
            Battle = new Battle { Id = battleId, GameId = _GAME_ID, CampaignMapTileId = tileId, RowVersion = [] },
            TurnQueueParticipants =
            [
                new TurnQueueParticipant { PlayerId = _ATTACKER_ID, TurnOrder = 1, Status = TurnQueueParticipantStatus.TakingTurn, IsActiveInLane = true },
                new TurnQueueParticipant { PlayerId = _DEFENDER_ID, TurnOrder = 2, Status = TurnQueueParticipantStatus.Pending, IsActiveInLane = true }
            ]
        };
    }
}
