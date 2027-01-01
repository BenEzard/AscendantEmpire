using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Classes;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Tests.Features.Maps.BattleMaps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="DeployForceHandler"/>: who reaches the battle map, and what is refused.
/// </summary>
/// <remarks>
/// In-memory. Every Unit deploys in the west, which is column 2. A <see cref="BattleUnit"/> has its Unit's id plus 500, so that the two cannot be confused.
/// </remarks>
[TestFixture]
internal class DeployForceHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _OTHER_PLAYER_ID = 2;
    private const int _COMMAND_ID = 5;
    private const int _BATTLE_ID = 10;
    private const int _CAMPAIGN_TILE_ID = 112;
    private const int _TEMPLATE_ID = 1;
    private const int _OTHER_TEMPLATE_ID = 2;
    private const int _MAP_SIZE = 20;
    private const int _FIRST_TILE_ID = 1_000;
    private const int _WEST_COLUMN = 2;

    [SetUp]
    public async Task SetUpBattleAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.GameIndex.Add(BattleMapTestData.NewGame(_GAME_ID, _MAP_SIZE));
        context.BattleMapIndex.Add(BattleMapTestData.NewIndex(1, _CAMPAIGN_TILE_ID, _FIRST_TILE_ID));
        context.BattleMap.AddRange(BattleMapTestData.NewBattleTiles(1, _FIRST_TILE_ID, _MAP_SIZE));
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

        context.Commands.Add(new Command { Id = _COMMAND_ID, GameId = _GAME_ID, OwnerPlayerId = _PLAYER_ID, CampaignMapTileId = _CAMPAIGN_TILE_ID });
        context.UnitTemplates.Add(new UnitTemplate { Id = _TEMPLATE_ID, DisplayName = "Settler", MapImagePath = "unit.png", BodyComponentId = 1 });
        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate { UnitTemplateId = _TEMPLATE_ID, DisplayName = "Settler", MapImagePath = "unit.png", BodyComponentId = 1 });

        await context.SaveChangesAsync();
    }

    [Test, Description("An undivided Command goes onto one tile together, and leaves a separated group behind.")]
    public async Task ShouldDeployOneGroupOfACommandAsync()
    {
        await AddPiecesAsync(BuildPiece(1, _COMMAND_ID), BuildPiece(2, _COMMAND_ID), BuildPiece(3, _COMMAND_ID, groupNumber: 1));

        ServiceResultBase result = await DeployAsync([501, 502], _WEST_COLUMN, 7);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
            Assert.That(await ReadTilesAsync(), Is.EqualTo(new[] { (501, TileId(_WEST_COLUMN, 7)), (502, TileId(_WEST_COLUMN, 7)), (503, null) }));
        }
    }

    [Test, Description("A tile holds one Unit Type, so a group that mixes them stays in the panel until it is divided.")]
    public async Task ShouldRefuseAGroupOfSeveralUnitTypesAsync()
    {
        BattleUnit otherType = BuildPiece(2, _COMMAND_ID);
        otherType.UnitInstance.UnitTemplateId = _OTHER_TEMPLATE_ID;
        await AddPiecesAsync(BuildPiece(1, _COMMAND_ID), otherType);

        ServiceResultBase result = await DeployAsync([501, 502], _WEST_COLUMN, 7);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Errors, Is.EqualTo(new[] { BattleTileRules.ONE_UNIT_TYPE_MESSAGE }));
            Assert.That(await ReadTilesAsync(), Is.EqualTo(new[] { (501, (int?)null), (502, null) }));
        }
    }

    [Test, Description("Pieces of a divided lone Unit are deployed one at a time, each to its own tile.")]
    public async Task ShouldDeployEachPieceOfALoneUnitSeparatelyAsync()
    {
        BattleUnit first = BuildPiece(1);
        await AddPiecesAsync(first, new BattleUnit { Id = 599, BattleId = _BATTLE_ID, UnitInstance = first.UnitInstance, BattleGroupNumber = 1, Size = 20, HealthyCount = 20 });

        await DeployAsync([501], _WEST_COLUMN, 7);
        await DeployAsync([599], _WEST_COLUMN, 8);

        Assert.That(await ReadTilesAsync(), Is.EqualTo(new[] { (501, TileId(_WEST_COLUMN, 7)), (599, TileId(_WEST_COLUMN, 8)) }));
    }

    [Test, Description("A wiped out Force is not on the field, so it does not hold its tile.")]
    public async Task ShouldDeployWhereAWipedOutForceStoodAsync()
    {
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2, tileId: TileId(_WEST_COLUMN, 7), healthy: 0));

        ServiceResultBase result = await DeployAsync([501], _WEST_COLUMN, 7);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
    }

    [TestCase(new int[0], 2, 7, ServiceResultStatus.GenericError, Description = "There has to be something to deploy.")]
    [TestCase(new[] { 501 }, 3, 7, ServiceResultStatus.GenericError, Description = "The tile is outside the west area.")]
    [TestCase(new[] { 501 }, 2, 1, ServiceResultStatus.GenericError, Description = "The column stops at the red border.")]
    [TestCase(new[] { 501 }, 2, 9, ServiceResultStatus.GenericError, Description = "An enemy holds the tile.")]
    [TestCase(new[] { 501 }, 2, 10, ServiceResultStatus.GenericError, Description = "The Player's own Force holds the tile.")]
    [TestCase(new[] { 504 }, 2, 7, ServiceResultStatus.GenericError, Description = "A deployed Force cannot be placed again.")]
    [TestCase(new[] { 502 }, 2, 7, ServiceResultStatus.GenericError, Description = "Part of a group would divide it without asking.")]
    [TestCase(new[] { 501, 502, 503 }, 2, 7, ServiceResultStatus.GenericError, Description = "Two Forces cannot share a tile.")]
    [TestCase(new[] { 505 }, 2, 7, ServiceResultStatus.Forbidden, Description = "Only the owner deploys a Force.")]
    [TestCase(new[] { 1 }, 2, 7, ServiceResultStatus.NotFound, Description = "A Unit's own id is not its id in the battle.")]
    public async Task ShouldRefuseAsync(int[] battleUnitIds, int x, int y, ServiceResultStatus expectedStatus)
    {
        await AddPiecesAsync(
            BuildPiece(1),
            BuildPiece(2, _COMMAND_ID),
            BuildPiece(3, _COMMAND_ID),
            BuildPiece(4, tileId: TileId(_WEST_COLUMN, 10)),
            BuildPiece(5, playerId: _OTHER_PLAYER_ID, tileId: TileId(_WEST_COLUMN, 9)));

        (int Id, int? TileId)[] before = await ReadTilesAsync();

        ServiceResultBase result = await DeployAsync(battleUnitIds, x, y);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(await ReadTilesAsync(), Is.EqualTo(before));
        }
    }

    [Test, Description("The other side waits for its own battle turn, or it could answer each placement as it is made.")]
    public async Task ShouldRefuseOutsideThePlayersBattleTurnAsync()
    {
        await AddPiecesAsync(BuildPiece(1, playerId: _OTHER_PLAYER_ID));

        ServiceResultBase result = await DeployAsync([501], _WEST_COLUMN, 7, _OTHER_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Errors, Is.EqualTo(new[] { "You can only deploy during your own battle turn." }));
            Assert.That(await ReadTilesAsync(), Is.EqualTo(new[] { (501, (int?)null) }));
        }
    }

    [Test, Description("A Force regrouped while it is being deployed stays in the panel, with none of its troops lost or doubled.")]
    public async Task ShouldRefuseWhenTheForceIsRegroupedMeanwhileAsync()
    {
        await AddPiecesAsync(BuildPiece(1, _COMMAND_ID), BuildPiece(2, _COMMAND_ID));
        var factory = new RacingDbContextFactory(DbFactory, () => RegroupAsync(DbFactory));

        ServiceResultBase result = await new DeployForceHandler(NullLogger<DeployForceHandler>.Instance, factory)
            .Handle(new DeployForceRequest(_GAME_ID, _PLAYER_ID, [501, 502], _WEST_COLUMN, 7), CancellationToken.None);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        BattleUnit[] pieces = await context.BattleUnits.ToArrayAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(pieces.Select(piece => (piece.UnitInstanceId, piece.HealthyCount, piece.BattleMapTileId)), Is.EquivalentTo(new[] { (1, 50, (int?)null), (2, 50, null) }));
        }
    }

    private static int? TileId(int x, int y) => _FIRST_TILE_ID + (y * _MAP_SIZE) + x;

    private static BattleUnit BuildPiece(int unitId, int? commandId = null, int? groupNumber = null, int playerId = _PLAYER_ID, int? tileId = null, int healthy = 50)
    {
        return new BattleUnit
        {
            Id = unitId + 500,
            BattleId = _BATTLE_ID,
            BattleGroupNumber = groupNumber,
            BattleMapTileId = tileId,
            Size = 50,
            HealthyCount = healthy,
            UnitInstance = TestUnits.WithCommand(
                new UnitInstance
                {
                    Id = unitId,
                    GameId = _GAME_ID,
                    PlayerId = playerId,
                    BattleId = _BATTLE_ID,
                    DeploymentArea = BattleDeploymentArea.West,
                    UnitTemplateId = _TEMPLATE_ID,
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

    private Task<ServiceResultBase> DeployAsync(int[] battleUnitIds, int x, int y, int playerId = _PLAYER_ID)
    {
        return new DeployForceHandler(NullLogger<DeployForceHandler>.Instance, DbFactory).Handle(new DeployForceRequest(_GAME_ID, playerId, battleUnitIds, x, y), CancellationToken.None);
    }

    /// <summary>Separates Units 1 and 2 of the Command.</summary>
    private static Task<ServiceResultBase> RegroupAsync(IDbContextFactory<AscendantEmpireContext> factory)
    {
        BattleGroup[] groups = [.. new[] { 1, 2 }.Select(unitId => new BattleGroup { Pieces = [new BattleGroupPiece { UnitInstanceId = unitId, Size = 50 }] })];

        return new SetBattleGroupsHandler(NullLogger<SetBattleGroupsHandler>.Instance, factory, Substitute.For<IMediator>())
            .Handle(new SetBattleGroupsRequest(_GAME_ID, _PLAYER_ID, groups), CancellationToken.None);
    }

    private async Task<(int Id, int? TileId)[]> ReadTilesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return [.. (await context.BattleUnits.AsNoTracking().OrderBy(piece => piece.Id).ToListAsync()).Select(piece => (piece.Id, piece.BattleMapTileId))];
    }
}
