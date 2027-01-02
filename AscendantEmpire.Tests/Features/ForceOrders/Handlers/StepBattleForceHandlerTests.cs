using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Domain.Enums.UnitDesigns;
using AscendantEmpire.Tests.Features.Maps.BattleMaps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="StepBattleForceHandler"/>: who moves together, what they pay, what is refused, and what is recorded.
/// </summary>
/// <remarks>
/// In-memory. A <see cref="BattleUnit"/> has its Unit's id plus 500, so that the two cannot be confused. The ground is level grassland unless a test changes it. The sequence allocator is
/// substituted, since allocation is raw SQL. What each kind of ground costs is covered by <see cref="Movement.BattleMovementRulesTests"/>.
/// </remarks>
[TestFixture]
internal class StepBattleForceHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _OTHER_PLAYER_ID = 2;
    private const int _COMMAND_ID = 5;
    private const int _BATTLE_ID = 10;
    private const int _CAMPAIGN_TILE_ID = 112;
    private const int _MAP_SIZE = 20;
    private const int _FIRST_TILE_ID = 1_000;
    private const int _SPEARMAN_ID = 1;
    private const int _HORSEMAN_ID = 2;
    private const int _UNCLASSED_ID = 3;
    private const int _PLAYER_TURN_ID = 70;
    private const int _TURN_SEQUENCE = 9;
    private const long _FULL_MOVEMENT = 6_000;

    private IBattleMapTreeReader _treeReader = null!;
    private IPlayerTurnService _playerTurnService = null!;
    private ICoalitionResolver _coalitionResolver = null!;

    [SetUp]
    public async Task SetUpBattleAsync()
    {
        _treeReader = Substitute.For<IBattleMapTreeReader>();
        _treeReader.GetTreesAsync(default!, default, default, default!, default!, default)
            .ReturnsForAnyArgs(ServiceResult<IReadOnlyList<bool>>.Succeed(new bool[_MAP_SIZE * _MAP_SIZE]));

        _playerTurnService = Substitute.For<IPlayerTurnService>();
        _playerTurnService.AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), _PLAYER_TURN_ID, 1, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<TurnSequenceBlock>.Succeed(new TurnSequenceBlock(_TURN_SEQUENCE, _TURN_SEQUENCE)));

        _coalitionResolver = Substitute.For<ICoalitionResolver>();
        _coalitionResolver.ResolveAsync(default!, default, default).ReturnsForAnyArgs(SoloCoalitions.From([_PLAYER_ID, _OTHER_PLAYER_ID]));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        AddTemplate(context, _SPEARMAN_ID, "Spearman", MovementClass.Foot);
        AddTemplate(context, _HORSEMAN_ID, "Horseman", MovementClass.Mounted);
        AddTemplate(context, _UNCLASSED_ID, "Unclassed", movementClass: null);
        context.CampaignMaps.Add(BattleMapTestData.NewCampaignTile(_GAME_ID, _CAMPAIGN_TILE_ID, x: 1, y: 1));
        context.PlayerTurns.Add(new PlayerTurn { Id = _PLAYER_TURN_ID, TurnQueueId = 1, PlayerId = _PLAYER_ID, RoundNumber = 1 });

        context.Commands.Add(new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _CAMPAIGN_TILE_ID });
        context.GameIndex.Add(BattleMapTestData.NewGame(_GAME_ID, _MAP_SIZE));
        context.BattleMapIndex.Add(BattleMapTestData.NewIndex(1, _CAMPAIGN_TILE_ID, _FIRST_TILE_ID));
        context.BattleMap.AddRange(BattleMapTestData.NewBattleTiles(1, _FIRST_TILE_ID, _MAP_SIZE));
        context.Battles.Add(new Battle { Id = _BATTLE_ID, GameId = _GAME_ID, CampaignMapTileId = _CAMPAIGN_TILE_ID });
        context.TurnQueues.Add(new TurnQueue
        {
            Id = 1,
            GameId = _GAME_ID,
            QueueType = TurnQueueType.Battle,
            BattleId = _BATTLE_ID,
            CurrentRoundNumber = 1,
            TurnQueueParticipants =
            [
                new TurnQueueParticipant { PlayerId = _PLAYER_ID, TurnOrder = 1, IsActiveInLane = true, Status = TurnQueueParticipantStatus.TakingTurn },
                new TurnQueueParticipant { PlayerId = _OTHER_PLAYER_ID, TurnOrder = 2, IsActiveInLane = true, Status = TurnQueueParticipantStatus.Pending }
            ]
        });

        await context.SaveChangesAsync();
    }

    [TestCase(MoveDirection.NorthEast, 8, 6, Description = "A diagonal step moves one tile each way, and North is up the map.")]
    [TestCase(MoveDirection.South, 7, 8, Description = "A straight step moves one tile.")]
    public async Task ShouldStepOntoTheNeighbouringTileAsync(MoveDirection direction, int expectedX, int expectedY)
    {
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7)));

        ServiceResultBase result = await StepAsync(501, direction);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
            Assert.That(await ReadTilesAsync(), Is.EqualTo(new[] { (501, TileId(expectedX, expectedY)) }));
        }
    }

    [Test, Description("Units that step together each pay their own cost, which differs here because scrub slows horses.")]
    public async Task ShouldChargeEachUnitItsOwnCostAsync()
    {
        await SetGroundAsync(TileId(8, 7), BattleMapBiomeType.Scrub);
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7), _COMMAND_ID), BuildPiece(2, TileId(7, 7), _COMMAND_ID, templateId: _HORSEMAN_ID));

        await StepAsync(501, MoveDirection.East);

        Assert.That(await ReadMovementAsync(), Is.EqualTo(new[] { 5_000L, 4_500L }));
    }

    [Test, Description("A step is charged by the group's own mode, never its Command's, which may have changed or differ from the other groups'.")]
    public async Task ShouldChargeByTheGroupsOwnMovementModeAsync([Values] MovementMode groupMode, [Values] MovementMode commandMode)
    {
        BattleUnit piece = BuildPiece(1, TileId(7, 7), _COMMAND_ID);
        piece.MovementMode = groupMode;
        await AddPiecesAsync(piece);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            (await context.Commands.SingleAsync(command => command.Id == _COMMAND_ID)).MovementMode = commandMode;
            await context.SaveChangesAsync();
        }

        await StepAsync(501, MoveDirection.East);

        long openGroundCost = groupMode switch
        {
            MovementMode.ForcedMarch => 750,
            MovementMode.Stealth => 2_000,
            _ => 1_000
        };

        Assert.That(await ReadMovementAsync(), Is.EqualTo(new[] { _FULL_MOVEMENT - openGroundCost }));
    }

    [Test, Description("One Unit that cannot enter the ground holds back its whole group, and the reason names it alone.")]
    public async Task ShouldRefuseTheWholeGroupWhenOneUnitCannotStepAsync()
    {
        await SetGroundAsync(TileId(8, 7), BattleMapBiomeType.Bog);
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7), _COMMAND_ID), BuildPiece(2, TileId(7, 7), _COMMAND_ID, templateId: _HORSEMAN_ID));

        ServiceResultBase result = await StepAsync(501, MoveDirection.East);

        Assert.That(result.Errors, Is.EqualTo(new[] { "Horseman #2: Cannot enter bog." }));
        await AssertNothingChangedAsync(TileId(7, 7), TileId(7, 7));
    }

    [Test, Description("A Unit that can learn to swim enters a river only once its own Player has finished discovering Swimming, as on the campaign map.")]
    public async Task ShouldLetAForceSwimOnlyOnceItsPlayerHasDiscoveredSwimmingAsync([Values] TechnologyStatus status, [Values(_PLAYER_ID, _OTHER_PLAYER_ID)] int technologyPlayerId)
    {
        await SwimmingTestData.AddTagAsync(DbFactory, _SPEARMAN_ID, CapabilityTagCodes.CAN_LEARN_SWIMMING);
        await SwimmingTestData.AddSwimmingTechnologyAsync(DbFactory, _GAME_ID, technologyPlayerId, status);
        await SetGroundAsync(TileId(8, 7), BattleMapBiomeType.MediumRiver);
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7)));

        ServiceResultBase result = await StepAsync(501, MoveDirection.East);

        bool canSwim = status == TechnologyStatus.Discovered && technologyPlayerId == _PLAYER_ID;
        Assert.That(result.Errors, Is.EqualTo(canSwim ? [] : new[] { $"Spearman #1: {SwimmingRules.NOT_LEARNED_MESSAGE}" }));
    }

    [Test, Description("A Command moves as one Force, so running out of movement is said once, while a reason that is one Unit's own still names it.")]
    public async Task ShouldReportALackOfMovementOnceForTheWholeForceAsync()
    {
        await SetGroundAsync(TileId(8, 7), BattleMapBiomeType.Bog);
        BattleUnit[] pieces =
        [
            BuildPiece(1, TileId(7, 7), _COMMAND_ID),
            BuildPiece(2, TileId(7, 7), _COMMAND_ID),
            BuildPiece(3, TileId(7, 7), _COMMAND_ID, templateId: _HORSEMAN_ID)
        ];

        foreach (BattleUnit piece in pieces)
        {
            piece.BattleMovementRemaining = 0;
        }

        await AddPiecesAsync(pieces);

        ServiceResultBase openGround = await StepAsync(501, MoveDirection.West);
        ServiceResultBase bog = await StepAsync(501, MoveDirection.East);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(openGround.Errors, Is.EqualTo(new[] { "This force has insufficient movement points remaining." }));
            Assert.That(bog.Errors, Is.EquivalentTo(new[] { "This force has insufficient movement points remaining.", "Horseman #3: Cannot enter bog." }));
        }
    }

    [Test, Description("An unnamed lone Unit goes by its template, so the Player can tell what was refused.")]
    public async Task ShouldNameALoneUnitByItsTemplateWhenRefusedAsync()
    {
        await SetGroundAsync(TileId(8, 7), BattleMapBiomeType.Bog);
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7), templateId: _HORSEMAN_ID));

        ServiceResultBase result = await StepAsync(501, MoveDirection.East);

        Assert.That(result.Errors, Is.EqualTo(new[] { "Horseman #1: Cannot enter bog." }));
    }

    [Test, Description("Without the ground there is no telling whether the step is allowed, so it is refused rather than let through.")]
    public async Task ShouldRefuseWhenTheTerrainCannotBeReadAsync()
    {
        _treeReader.GetTreesAsync(default!, default, default, default!, default!, default).ReturnsForAnyArgs(ServiceResult<IReadOnlyList<bool>>.Fail("No trees."));
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7)));

        ServiceResultBase result = await StepAsync(501, MoveDirection.East);

        Assert.That(result.Errors, Is.EqualTo(new[] { "The ground could not be read, so the force was not moved." }));
        await AssertNothingChangedAsync(TileId(7, 7));
    }

    [Test, Description("A step the rules have no answer for is a bug, so it is logged as an error as well as refused.")]
    public async Task ShouldLogARuleFaultAsAnErrorAsync()
    {
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7), templateId: _UNCLASSED_ID));
        CapturingLogger<StepBattleForceHandler> logger = new();

        await StepAsync(501, MoveDirection.East, logger: logger);

        Assert.That(logger.Entries.Count(entry => entry.Level == LogLevel.Error), Is.EqualTo(1));
        await AssertNothingChangedAsync(TileId(7, 7));
    }

    [Test, Description("A step that cannot be given its place in the Turn is not made, because it would be missing from the history.")]
    public async Task ShouldRefuseAStepThatCannotBeRecordedAsync()
    {
        _playerTurnService.AllocateSequenceAsync(default!, default, default, default).ReturnsForAnyArgs(ServiceResult<TurnSequenceBlock>.Fail("The Turn has ended."));
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7)));

        ServiceResultBase result = await StepAsync(501, MoveDirection.East);

        Assert.That(result.HasSucceeded, Is.False);
        await AssertNothingChangedAsync(TileId(7, 7));
    }

    [Test, Description("Each Unit has its own history row, sharing the step's sequence and stamped with the battle lane's Turn.")]
    public async Task ShouldRecordTheStepForEachUnitAsync()
    {
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7), _COMMAND_ID), BuildPiece(2, TileId(7, 7), _COMMAND_ID, templateId: _HORSEMAN_ID));

        await StepAsync(501, MoveDirection.East);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        List<BattleMovementHistory> rows = await context.BattleMovementHistory.OrderBy(row => row.BattleUnitId).ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rows.Select(row => (row.BattleUnitId, row.UnitInstanceId, row.UnitTemplateId)), Is.EqualTo(new[] { (501, 1, _SPEARMAN_ID), (502, 2, _HORSEMAN_ID) }));
            Assert.That(rows.Select(row => (row.GameId, row.BattleId, row.CommandId, row.PlayerId)), Is.All.EqualTo((_GAME_ID, _BATTLE_ID, (int?)_COMMAND_ID, _PLAYER_ID)));
            Assert.That(rows.Select(row => ((int?)row.FromBattleMapTileId, (int?)row.ToBattleMapTileId)), Is.All.EqualTo((TileId(7, 7), TileId(8, 7))));
            Assert.That(rows.Select(row => (row.PlayerTurnId, row.TurnSequence)), Is.All.EqualTo((_PLAYER_TURN_ID, _TURN_SEQUENCE)));
        }
    }

    [TestCase(8, 7, true, true, Description = "An enemy beside the step sees both ends of it.")]
    [TestCase(12, 7, false, true, Description = "An enemy three tiles from where the step ends sees only that end.")]
    [TestCase(5, 7, true, false, Description = "An enemy three tiles from where the step began sees only that end.")]
    public async Task ShouldRecordOnceWhatAnEnemySawOfACommandsStepAsync(int enemyX, int enemyY, bool sawFrom, bool sawTo)
    {
        // Every Unit sees three tiles.
        await AddPiecesAsync(BuildPiece(1, TileId(8, 8), _COMMAND_ID), BuildPiece(2, TileId(8, 8), _COMMAND_ID), BuildPiece(3, TileId(enemyX, enemyY), playerId: _OTHER_PLAYER_ID));

        await StepAsync(501, MoveDirection.East);

        Assert.That(await ReadWitnessesAsync(), Is.EqualTo(new[] { (_PLAYER_TURN_ID, _TURN_SEQUENCE, _OTHER_PLAYER_ID, sawFrom, sawTo) }));
    }

    [Test, Description("A step is no secret kept from its own side, and an enemy out of range, wiped out or not yet deployed sees nothing.")]
    public async Task ShouldRecordNoWitnessWhenNoEnemyCanSeeAsync()
    {
        await AddPiecesAsync(
            BuildPiece(1, TileId(7, 7)),
            BuildPiece(2, TileId(7, 9)),
            BuildPiece(3, TileId(15, 15), playerId: _OTHER_PLAYER_ID),
            BuildPiece(4, TileId(8, 8), playerId: _OTHER_PLAYER_ID, healthy: 0),
            BuildPiece(5, null, playerId: _OTHER_PLAYER_ID));

        await StepAsync(501, MoveDirection.East);

        Assert.That(await ReadWitnessesAsync(), Is.Empty);
    }

    [Test, Description("As on the campaign map, what one member of a coalition sees is recorded for all of them, and the acting Player's allies are left out.")]
    public async Task ShouldShareWhatACoalitionSawAsync()
    {
        _coalitionResolver.ResolveAsync(default!, default, default).ReturnsForAnyArgs([new VisionCoalition(1, [_PLAYER_ID, 4]), new VisionCoalition(2, [_OTHER_PLAYER_ID, 3])]);
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7)), BuildPiece(2, TileId(8, 8), playerId: _OTHER_PLAYER_ID), BuildPiece(3, TileId(6, 6), playerId: 4));

        await StepAsync(501, MoveDirection.East);

        Assert.That((await ReadWitnessesAsync()).Select(witness => witness.PlayerId), Is.EqualTo(new[] { _OTHER_PLAYER_ID, 3 }));
    }

    [Test, Description("A group moves as one Force, leaving the Command's other groups, those still waiting and the wiped out where they are.")]
    public async Task ShouldMoveTheWholeGroupAndNothingElseAsync()
    {
        await AddPiecesAsync(
            BuildPiece(1, TileId(7, 7), _COMMAND_ID),
            BuildPiece(2, TileId(7, 7), _COMMAND_ID),
            BuildPiece(3, TileId(9, 9), _COMMAND_ID, groupNumber: 1),
            BuildPiece(4, null, _COMMAND_ID),
            BuildPiece(5, TileId(7, 7), _COMMAND_ID, healthy: 0));

        await StepAsync(502, MoveDirection.East);

        Assert.That(await ReadTilesAsync(), Is.EqualTo(new[] { (501, TileId(8, 7)), (502, TileId(8, 7)), (503, TileId(9, 9)), (504, null), (505, TileId(7, 7)) }));
    }

    [Test, Description("The pieces of a divided lone Unit are separate Forces.")]
    public async Task ShouldMoveOnePieceOfALoneUnitAsync()
    {
        BattleUnit first = BuildPiece(1, TileId(7, 7));
        await AddPiecesAsync(first, new BattleUnit { Id = 599, BattleId = _BATTLE_ID, UnitInstance = first.UnitInstance, BattleGroupNumber = 1, BattleMapTileId = TileId(7, 9), Size = 20, HealthyCount = 20, BattleMovementRemaining = _FULL_MOVEMENT });

        await StepAsync(599, MoveDirection.East);

        Assert.That(await ReadTilesAsync(), Is.EqualTo(new[] { (501, TileId(7, 7)), (599, TileId(8, 9)) }));
    }

    [Test, Description("A wiped out Force is not on the field, so it does not hold its tile.")]
    public async Task ShouldStepWhereAWipedOutForceStoodAsync()
    {
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7)), BuildPiece(2, TileId(8, 7), healthy: 0));

        ServiceResultBase result = await StepAsync(501, MoveDirection.East);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
    }

    [TestCase(501, MoveDirection.West, ServiceResultStatus.GenericError, Description = "The west column is the last inside the red border.")]
    [TestCase(502, MoveDirection.SouthEast, ServiceResultStatus.GenericError, Description = "The south-east corner is the last tile inside the red border.")]
    [TestCase(501, MoveDirection.North, ServiceResultStatus.GenericError, Description = "An enemy holds the tile.")]
    [TestCase(501, MoveDirection.South, ServiceResultStatus.GenericError, Description = "The Player's own Force holds the tile.")]
    [TestCase(505, MoveDirection.East, ServiceResultStatus.GenericError, Description = "A Force waiting to be deployed is nowhere to step from.")]
    [TestCase(506, MoveDirection.East, ServiceResultStatus.GenericError, Description = "A wiped out Force cannot move.")]
    [TestCase(501, (MoveDirection)8, ServiceResultStatus.GenericError, Description = "There are only eight directions.")]
    [TestCase(503, MoveDirection.East, ServiceResultStatus.Forbidden, Description = "Only the owner moves a Force.")]
    [TestCase(1, MoveDirection.East, ServiceResultStatus.NotFound, Description = "A Unit's own id is not its id in the battle.")]
    public async Task ShouldRefuseAsync(int battleUnitId, MoveDirection direction, ServiceResultStatus expectedStatus)
    {
        await AddPiecesAsync(
            BuildPiece(1, TileId(2, 7)),
            BuildPiece(2, TileId(17, 17)),
            BuildPiece(3, TileId(2, 6), playerId: _OTHER_PLAYER_ID),
            BuildPiece(4, TileId(2, 8)),
            BuildPiece(5, null),
            BuildPiece(6, TileId(10, 10), healthy: 0));

        (int Id, int? TileId)[] before = await ReadTilesAsync();

        ServiceResultBase result = await StepAsync(battleUnitId, direction);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(await ReadTilesAsync(), Is.EqualTo(before));
        }
    }

    [Test, Description("The other side waits for its own battle turn.")]
    public async Task ShouldRefuseOutsideThePlayersBattleTurnAsync()
    {
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7), playerId: _OTHER_PLAYER_ID));

        ServiceResultBase result = await StepAsync(501, MoveDirection.East, _OTHER_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Errors, Is.EqualTo(new[] { "You can only move your forces during your own battle turn." }));
            Assert.That(await ReadTilesAsync(), Is.EqualTo(new[] { (501, TileId(7, 7)) }));
        }
    }

    private static int? TileId(int x, int y) => _FIRST_TILE_ID + (y * _MAP_SIZE) + x;

    private static void AddTemplate(AscendantEmpireContext context, int id, string name, MovementClass? movementClass)
    {
        context.UnitTemplates.Add(new UnitTemplate { Id = id, DisplayName = name, MapImagePath = "unit.png", BodyComponentId = 1 });
        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = id,
            DisplayName = name,
            MapImagePath = "unit.png",
            BodyComponentId = 1,
            MovementClass = movementClass,
            BattlefieldMovementPoints = _FULL_MOVEMENT,
            TotalSight = 1_000
        });
    }

    private static BattleUnit BuildPiece(int unitId, int? tileId, int? commandId = null, int? groupNumber = null, int playerId = _PLAYER_ID, int healthy = 50, int templateId = _SPEARMAN_ID)
    {
        return new BattleUnit
        {
            Id = unitId + 500,
            BattleId = _BATTLE_ID,
            BattleGroupNumber = groupNumber,
            BattleMapTileId = tileId,
            Size = 50,
            HealthyCount = healthy,
            BattleMovementRemaining = _FULL_MOVEMENT,
            UnitInstance = TestUnits.WithCommand(
                new UnitInstance
                {
                    Id = unitId,
                    GameId = _GAME_ID,
                    PlayerId = playerId,
                    BattleId = _BATTLE_ID,
                    UnitTemplateId = templateId,
                    InitialStrength = 50,
                    HealthyCount = healthy
                },
                commandId)
        };
    }

    private async Task AddPiecesAsync(params BattleUnit[] pieces)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.BattleUnits.AddRange(pieces);
        await context.SaveChangesAsync();
    }

    private Task<ServiceResultBase> StepAsync(int battleUnitId, MoveDirection direction, int playerId = _PLAYER_ID, ILogger<StepBattleForceHandler>? logger = null)
    {
        StepBattleForceHandler handler = new(
            logger ?? NullLogger<StepBattleForceHandler>.Instance,
            DbFactory,
            new BattleMapTerrainReader(NullLogger<BattleMapTerrainReader>.Instance, _treeReader),
            new BattleWitnessReader(_coalitionResolver, TestGameSettings.Create()),
            new BattleMovementWriter(NullLogger<BattleMovementWriter>.Instance, _playerTurnService));

        return handler.Handle(new StepBattleForceRequest(_GAME_ID, playerId, battleUnitId, direction), CancellationToken.None);
    }

    private async Task SetGroundAsync(int? tileId, BattleMapBiomeType ground)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        (await context.BattleMap.SingleAsync(tile => tile.Id == tileId)).BattleMapBiomeTypeId = ground;
        await context.SaveChangesAsync();
    }

    /// <summary>Checks that every piece is where it was with all of its movement, and that nothing was recorded.</summary>
    private async Task AssertNothingChangedAsync(params int?[] tileIds)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReadTilesAsync()).Select(piece => piece.TileId), Is.EqualTo(tileIds));
            Assert.That(await ReadMovementAsync(), Is.All.EqualTo(_FULL_MOVEMENT));
            Assert.That(await context.BattleMovementHistory.AnyAsync(), Is.False);
            Assert.That(await context.BattleMovementWitnesses.AnyAsync(), Is.False);
        }
    }

    private async Task<long[]> ReadMovementAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.BattleUnits.OrderBy(piece => piece.Id).Select(piece => piece.BattleMovementRemaining).ToArrayAsync();
    }

    private async Task<(int PlayerTurnId, int TurnSequence, int PlayerId, bool SawFrom, bool SawTo)[]> ReadWitnessesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return [.. (await context.BattleMovementWitnesses.OrderBy(row => row.PlayerId).ToListAsync()).Select(row => (row.PlayerTurnId, row.TurnSequence, row.PlayerId, row.SawFrom, row.SawTo))];
    }

    private async Task<(int Id, int? TileId)[]> ReadTilesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return [.. (await context.BattleUnits.AsNoTracking().OrderBy(piece => piece.Id).ToListAsync()).Select(piece => (piece.Id, piece.BattleMapTileId))];
    }
}
