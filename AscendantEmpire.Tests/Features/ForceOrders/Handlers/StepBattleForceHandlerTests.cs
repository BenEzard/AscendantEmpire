using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;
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
/// Tests for <see cref="StepBattleForceHandler"/>: who moves together, and what is refused.
/// </summary>
/// <remarks>
/// In-memory. A <see cref="BattleUnit"/> has its Unit's id plus 500, so that the two cannot be confused. The ground is a cliff between every pair of columns.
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

    [SetUp]
    public async Task SetUpBattleAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.GameIndex.Add(BattleMapTestData.NewGame(_GAME_ID, _MAP_SIZE));
        context.BattleMapIndex.Add(BattleMapTestData.NewIndex(1, _CAMPAIGN_TILE_ID, _FIRST_TILE_ID));
        context.BattleMap.AddRange(BattleMapTestData.NewBattleTiles(1, _FIRST_TILE_ID, _MAP_SIZE, position => position % 2 == 0 ? -2 : 5));
        context.Battles.Add(new Battle { Id = _BATTLE_ID, GameId = _GAME_ID, CampaignMapTileId = _CAMPAIGN_TILE_ID });
        context.TurnQueues.Add(new TurnQueue
        {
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

    [Test, Description("Movement is unrestrained for now, so a Force with none left still moves and one with some keeps it.")]
    public async Task ShouldNeitherNeedNorSpendMovementAsync()
    {
        await AddPiecesAsync(BuildPiece(1, TileId(7, 7), movement: 0), BuildPiece(2, TileId(10, 10), movement: 6_000));

        await StepAsync(501, MoveDirection.East);
        await StepAsync(502, MoveDirection.East);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        BattleUnit[] pieces = await context.BattleUnits.OrderBy(piece => piece.Id).ToArrayAsync();

        Assert.That(pieces.Select(piece => (piece.BattleMapTileId, piece.BattleMovementRemaining)), Is.EqualTo(new[] { (TileId(8, 7), 0L), (TileId(11, 10), 6_000L) }));
    }

    // TODO COMM-12: Remove this along with the preview.
    [Test, Description("The log says what each step would have cost or why it would be refused, while the step itself still goes ahead for free.")]
    public async Task ShouldLogWhatTheStepWouldHaveCostAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.CampaignMaps.Add(BattleMapTestData.NewCampaignTile(_GAME_ID, _CAMPAIGN_TILE_ID, x: 1, y: 1));
            context.UnitTemplates.Add(new UnitTemplate { Id = 1, DisplayName = "Spearman", MapImagePath = "unit.png", BodyComponentId = 1 });
            context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
            {
                UnitTemplateId = 1,
                DisplayName = "Spearman",
                MapImagePath = "unit.png",
                BodyComponentId = 1,
                MovementClass = MovementClass.Foot,
                BattlefieldMovementPoints = 6_000,
                Capabilities = [new CompiledUnitTemplateCapability { TagCode = CapabilityTagCodes.ROCK_CLIMBER, DisplayName = "Rock Climber" }]
            });
            await context.SaveChangesAsync();
        }

        await AddPiecesAsync(BuildPiece(1, TileId(6, 7), movement: 6_000));
        CapturingLogger<StepBattleForceHandler> logger = new();

        await StepAsync(501, MoveDirection.East, logger: logger);
        await StepAsync(501, MoveDirection.East, logger: logger);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Entries.Select(entry => entry.Message).Where(message => message.StartsWith("Step cost preview")), Is.EqualTo(new[]
            {
                "Step cost preview: Battle Unit Id 501 stepping East onto Grassland would pay 6 of 6.",
                "Step cost preview: Battle Unit Id 501 stepping East onto Grassland would be refused: Cannot descend this cliff without abseiling training."
            }));
            Assert.That(await ReadTilesAsync(), Is.EqualTo(new[] { (501, TileId(8, 7)) }));
        }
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
        await AddPiecesAsync(first, new BattleUnit { Id = 599, BattleId = _BATTLE_ID, UnitInstance = first.UnitInstance, BattleGroupNumber = 1, BattleMapTileId = TileId(7, 9), Size = 20, HealthyCount = 20 });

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

    private static BattleUnit BuildPiece(int unitId, int? tileId, int? commandId = null, int? groupNumber = null, int playerId = _PLAYER_ID, int healthy = 50, long movement = 0)
    {
        return new BattleUnit
        {
            Id = unitId + 500,
            BattleId = _BATTLE_ID,
            BattleGroupNumber = groupNumber,
            BattleMapTileId = tileId,
            Size = 50,
            HealthyCount = healthy,
            BattleMovementRemaining = movement,
            UnitInstance = new UnitInstance
            {
                Id = unitId,
                GameId = _GAME_ID,
                PlayerId = playerId,
                CommandId = commandId,
                BattleId = _BATTLE_ID,
                UnitTemplateId = 1,
                InitialStrength = 50,
                HealthyCount = healthy
            }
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
        IBattleMapTreeReader treeReader = Substitute.For<IBattleMapTreeReader>();
        treeReader.GetTreesAsync(default!, default, default, default!, default!, default)
            .ReturnsForAnyArgs(ServiceResult<IReadOnlyList<bool>>.Succeed(new bool[_MAP_SIZE * _MAP_SIZE]));

        BattleMapTerrainReader terrainReader = new(NullLogger<BattleMapTerrainReader>.Instance, treeReader);

        return new StepBattleForceHandler(logger ?? NullLogger<StepBattleForceHandler>.Instance, DbFactory, terrainReader).Handle(new StepBattleForceRequest(_GAME_ID, playerId, battleUnitId, direction), CancellationToken.None);
    }

    private async Task<(int Id, int? TileId)[]> ReadTilesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return [.. (await context.BattleUnits.AsNoTracking().OrderBy(piece => piece.Id).ToListAsync()).Select(piece => (piece.Id, piece.BattleMapTileId))];
    }
}
