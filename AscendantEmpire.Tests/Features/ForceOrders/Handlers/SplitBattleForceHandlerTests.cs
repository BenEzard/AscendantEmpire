using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Classes;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.ForceOrders.BattleActions;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.ForceOrders.SplitBattleForce;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Domain.Enums.UnitDesigns;
using AscendantEmpire.Tests.Features.Maps.BattleMaps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="SplitBattleForceHandler"/>: where each part goes, what everyone pays, and what is refused.
/// </summary>
/// <remarks>
/// In-memory. A <see cref="BattleUnit"/> has its Unit's id plus 500, so that the two cannot be confused. The Command stands at (7, 7) on level grassland unless a test changes it.
/// </remarks>
[TestFixture]
internal class SplitBattleForceHandlerTests : InMemoryTestBase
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
    private const int _PLAYER_TURN_ID = 70;
    private const int _UNIT_SIZE = 50;
    private const long _FULL_MOVEMENT = 6_000;
    private const string _CHANGED_MESSAGE = "This force has changed since you gave this order, so it was not split.";

    private static readonly BattleSplitPart[][] _malformedSplits =
    [
        [Part(MoveDirection.North, 501), Part(MoveDirection.East, 502)],
        [Part(null, 501), Part(null, 502)],
        [Part(null, 501, 502)],
        [Part(null, 501, 502), Part(MoveDirection.East)],
        [Part(null, 501, 502), Part(MoveDirection.East, 501)]
    ];

    private IBattleMapTreeReader _treeReader = null!;
    private IPlayerTurnService _playerTurnService = null!;

    [SetUp]
    public async Task SetUpBattleAsync()
    {
        _treeReader = Substitute.For<IBattleMapTreeReader>();
        _treeReader.GetTreesAsync(default!, default, default, default!, default!, default)
            .ReturnsForAnyArgs(ServiceResult<IReadOnlyList<bool>>.Succeed(new bool[_MAP_SIZE * _MAP_SIZE]));

        _playerTurnService = Substitute.For<IPlayerTurnService>();
        _playerTurnService.AllocateSequenceAsync(Arg.Any<AscendantEmpireContext>(), _PLAYER_TURN_ID, 1, Arg.Any<CancellationToken>())
            .Returns(
                ServiceResult<TurnSequenceBlock>.Succeed(new TurnSequenceBlock(9, 9)),
                ServiceResult<TurnSequenceBlock>.Succeed(new TurnSequenceBlock(10, 10)),
                ServiceResult<TurnSequenceBlock>.Succeed(new TurnSequenceBlock(11, 11)));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        AddTemplate(context, _SPEARMAN_ID, "Spearman", MovementClass.Foot, LeadershipModel.Commissioned);
        AddTemplate(context, _HORSEMAN_ID, "Horseman", MovementClass.Mounted, LeadershipModel.Unled);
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
            TurnQueueParticipants = [new TurnQueueParticipant { PlayerId = _PLAYER_ID, TurnOrder = 1, IsActiveInLane = true, Status = TurnQueueParticipantStatus.TakingTurn }]
        });

        await context.SaveChangesAsync();
    }

    [Test, Description("One part stays and the others go to their own tiles, each a group of its own and recorded as a step.")]
    public async Task ShouldSendEachPartToItsOwnTileAsync()
    {
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2), BuildPiece(3));

        ServiceResultBase result = await SplitAsync(Part(null, 501), Part(MoveDirection.East, 502), Part(MoveDirection.North, 503));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var history = (await context.BattleMovementHistory.OrderBy(row => row.BattleUnitId).ToListAsync()).Select(row => (row.BattleUnitId, row.TurnSequence));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent), () => string.Join("; ", result.Errors));
            Assert.That(await ReadPiecesAsync(), Is.EqualTo(new[]
            {
                (501, (int?)TileId(7, 7), (int?)null, 5_000L),
                (502, TileId(8, 7), 1, 4_000L),
                (503, TileId(7, 6), 2, 4_000L)
            }));
            Assert.That(history, Is.EqualTo(new[] { (502, 9), (503, 10) }));
        }
    }

    [Test, Description("Every part keeps the mode the group had, whether it is a whole Unit, a new piece or what stays.")]
    public async Task ShouldKeepTheMovementModeInEveryPartAsync([Values] MovementMode mode)
    {
        BattleUnit[] pieces = [BuildPiece(1), BuildPiece(2)];
        Array.ForEach(pieces, piece => piece.MovementMode = mode);
        await AddPiecesAsync(pieces);

        await SplitAsync(CutPart(null, (501, 30)), CutPart(MoveDirection.East, (501, 20)), Part(MoveDirection.North, 502));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.BattleUnits.Select(piece => piece.MovementMode).ToListAsync(), Is.EqualTo(new[] { mode, mode, mode }));
    }

    [Test, Description("However a Unit is cut, no troops are made or lost, each piece pays from what the Unit had left, and each step is recorded against the piece that took it.")]
    public async Task ShouldCutAUnitBetweenPartsAsync([Values] bool isSomeStaying, [Values(0, 7, 33)] int injured, [Values(3_000, _FULL_MOVEMENT)] long movement)
    {
        await SetGroundAsync(TileId(8, 7), BattleMapBiomeType.Bog);
        await AddPiecesAsync(BuildPiece(1, movement: movement, healthy: 41 - injured, injured: injured), BuildPiece(2));

        ServiceResultBase result = await SplitAsync(
            CutPart(MoveDirection.East, (501, 10), (501, 10)),
            CutPart(MoveDirection.North, (501, isSomeStaying ? 20 : 30)),
            isSomeStaying ? CutPart(null, (501, 10), (502, _UNIT_SIZE)) : Part(null, 502));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        BattleUnit[] pieces = await context.BattleUnits.AsNoTracking().Where(piece => piece.UnitInstanceId == 1).ToArrayAsync();
        List<BattleMovementHistory> history = await context.BattleMovementHistory.ToListAsync();

        // By tile: the size there, and what the ground and the split cost.
        Dictionary<int, (int Size, long Cost)> expected = new() { [TileId(8, 7)] = (20, 3_000), [TileId(7, 6)] = (isSomeStaying ? 20 : 30, 2_000) };

        if (isSomeStaying)
        {
            expected[TileId(7, 7)] = (10, 1_000);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent), () => string.Join("; ", result.Errors));
            Assert.That(pieces.Select(piece => (piece.BattleMapTileId!.Value, piece.Size, piece.BattleMovementRemaining)), Is.EquivalentTo(expected.Select(tile => (tile.Key, tile.Value.Size, movement - tile.Value.Cost))));
            Assert.That((pieces.Sum(piece => piece.HealthyCount), pieces.Sum(piece => piece.InjuredCount)), Is.EqualTo((41 - injured, injured)));
            Assert.That(pieces.Select(piece => piece.BattleGroupNumber), Is.Unique);
            Assert.That(history.Select(step => (step.BattleUnitId, step.ToBattleMapTileId)), Is.EquivalentTo(pieces.Where(piece => piece.BattleMapTileId != TileId(7, 7)).Select(piece => (piece.Id, piece.BattleMapTileId!.Value))));
            Assert.That(pieces.SingleOrDefault(piece => piece.BattleMapTileId == TileId(7, 7))?.Id, Is.EqualTo(isSomeStaying ? 501 : null), "The part that stays keeps its id, so that it stays selected.");
        }
    }

    [Test, Description("The same cut sent again is refused, wherever the Unit's first piece went.")]
    public async Task ShouldRefuseACutThatHasAlreadyHappenedAsync([Values] bool isSomeStaying)
    {
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2));
        BattleSplitPart[] parts = isSomeStaying
            ? [CutPart(null, (501, 30), (502, _UNIT_SIZE)), CutPart(MoveDirection.East, (501, 20))]
            : [Part(null, 502), CutPart(MoveDirection.East, (501, 20)), CutPart(MoveDirection.North, (501, 30))];

        await SplitAsync(parts);
        var afterFirst = await ReadPiecesAsync();
        ServiceResultBase second = await SplitAsync(parts);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(second.Errors, Is.EqualTo(new[] { _CHANGED_MESSAGE }));
            Assert.That(await ReadPiecesAsync(), Is.EqualTo(afterFirst));
        }
    }

    [TestCase(_HORSEMAN_ID, 50, 50, 25, "Horseman #1 has no formations, so it can only move whole in a battle.", Description = "An unled Unit has no formations to cut.")]
    [TestCase(_SPEARMAN_ID, 46, 46, 10, "Spearman #1 does not fit your military organisation, so it can only move whole.", Description = "Nor has one whose size does not fit the Player's tiers.")]
    [TestCase(_SPEARMAN_ID, 50, 50, 5, "Spearman #1 can only be divided into formations of 10.", Description = "A cut follows the tiers.")]
    [TestCase(_SPEARMAN_ID, 50, 1, 10, "Too few of Spearman #1's troops are left to divide it that way.", Description = "No piece is left empty.")]
    [TestCase(_SPEARMAN_ID, 50, 50, 60, _CHANGED_MESSAGE, Description = "More cannot be cut out than there is.")]
    public async Task ShouldRefuseACutTheUnitCannotMakeAsync(int templateId, int size, int healthy, int cutSize, string expectedError)
    {
        await AddPiecesAsync(BuildPiece(1, templateId: templateId, size: size, healthy: healthy), BuildPiece(2, templateId: templateId));

        await AssertRefusedAsync(expectedError, CutPart(null, (501, Math.Max(size - cutSize, 1)), (502, _UNIT_SIZE)), CutPart(MoveDirection.East, (501, cutSize)));
    }

    [Test, Description("A Unit that moves pays 1 on top of its step, here 2 for bog, and one that stays pays only the 1.")]
    public async Task ShouldChargeTheStepAndTheSplitAsync()
    {
        await SetGroundAsync(TileId(8, 7), BattleMapBiomeType.Bog);
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2, movement: 3_000));

        await SplitAsync(Part(null, 501), Part(MoveDirection.East, 502));

        Assert.That((await ReadPiecesAsync()).Select(piece => (piece.TileId, piece.Movement)), Is.EqualTo(new[] { ((int?)TileId(7, 7), 5_000L), (TileId(8, 7), 0L) }));
    }

    [Test, Description("A Unit that could pay for its step, but not for the split as well, stops the whole split.")]
    public async Task ShouldRefuseAStepThatLeavesNothingForTheSplitAsync()
    {
        await SetGroundAsync(TileId(8, 7), BattleMapBiomeType.Bog);
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2, movement: 2_000));

        await AssertRefusedAsync("Spearman #2: Insufficient movement points remain. Need: 3, Have: 2", Part(null, 501), Part(MoveDirection.East, 502));
    }

    [Test, Description("A new group does not take the number of one still waiting to be deployed, or the two would become one Force.")]
    public async Task ShouldNotReuseTheNumberOfAWaitingGroupAsync([Values] bool isCommandOfOneUnit)
    {
        BattleUnit first = BuildPiece(1);

        if (isCommandOfOneUnit)
        {
            await AddPiecesAsync(first, new BattleUnit { Id = 599, BattleId = _BATTLE_ID, UnitInstance = first.UnitInstance, BattleGroupNumber = 1, Size = 20, HealthyCount = 20 });
            await SplitAsync(CutPart(null, (501, 30)), CutPart(MoveDirection.East, (501, 20)));
        }
        else
        {
            await AddPiecesAsync(first, BuildPiece(2), BuildPiece(3, isDeployed: false, groupNumber: 1));
            await SplitAsync(Part(null, 501), Part(MoveDirection.East, 502));
        }

        Assert.That((await ReadPiecesAsync()).Select(piece => piece.GroupNumber), Is.EquivalentTo(new int?[] { null, 1, 2 }));
    }

    [Test, Description("Ground is judged for each part, so one that is closed to horses can still be entered by those on foot.")]
    public async Task ShouldJudgeTheGroundForThePartThatEntersItAsync()
    {
        await SetGroundAsync(TileId(8, 7), BattleMapBiomeType.Bog);
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2, templateId: _HORSEMAN_ID));

        ServiceResultBase result = await SplitAsync(Part(null, 502), Part(MoveDirection.East, 501));

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent), () => string.Join("; ", result.Errors));
    }

    [Test, Description("A tile holds one Unit Type, so no part may mix them, whether it stays or goes.")]
    public async Task ShouldRefuseAPartOfSeveralUnitTypesAsync([Values] bool isMixedPartStaying)
    {
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2, templateId: _HORSEMAN_ID), BuildPiece(3));

        BattleSplitPart[] parts = isMixedPartStaying
            ? [Part(null, 501, 502), Part(MoveDirection.East, 503)]
            : [Part(null, 503), Part(MoveDirection.East, 501, 502)];

        await AssertRefusedAsync(BattleTileRules.ONE_UNIT_TYPE_MESSAGE, parts);
    }

    [Test, Description("One part that cannot enter its tile stops the whole split.")]
    public async Task ShouldRefuseTheWholeSplitWhenOnePartCannotEnterItsTileAsync()
    {
        await SetGroundAsync(TileId(8, 7), BattleMapBiomeType.Bog);
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2, templateId: _HORSEMAN_ID), BuildPiece(3));

        await AssertRefusedAsync("Horseman #2: Cannot enter bog.", Part(null, 501), Part(MoveDirection.North, 503), Part(MoveDirection.East, 502));
    }

    [Test, Description("Another Force holds its tile, even one the Player cannot see.")]
    public async Task ShouldRefuseAnOccupiedTileAsync()
    {
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2), BuildPiece(3, playerId: _OTHER_PLAYER_ID, commandId: null, x: 8));

        await AssertRefusedAsync(BattleGroupStepRules.OCCUPIED_MESSAGE, Part(null, 501), Part(MoveDirection.East, 502));
    }

    [Test, Description("Two parts cannot share a tile.")]
    public async Task ShouldRefuseTwoPartsOnOneTileAsync()
    {
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2), BuildPiece(3));

        await AssertRefusedAsync("Each part needs a tile of its own.", Part(null, 501), Part(MoveDirection.East, 502), Part(MoveDirection.East, 503));
    }

    [Test, Description("The red border holds for a split as it does for a step.")]
    public async Task ShouldRefuseATileOutsideTheBorderAsync()
    {
        await AddPiecesAsync(BuildPiece(1, x: 2), BuildPiece(2, x: 2));

        await AssertRefusedAsync(BattleGroupStepRules.OUTSIDE_BATTLEFIELD_MESSAGE, Part(null, 501), Part(MoveDirection.West, 502));
    }

    [Test, Description("One Unit without the movement to pay stops the whole split, even if it would stay.")]
    public async Task ShouldRefuseWhenAUnitCannotPayAsync()
    {
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2, movement: 999));

        await AssertRefusedAsync("Spearman #2 needs 1 movement point to split.", Part(null, 502), Part(MoveDirection.East, 501));
    }

    [Test, Description("A Force is split only during its owner's battle turn.")]
    public async Task ShouldRefuseOutsideThePlayersBattleTurnAsync()
    {
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2));

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            (await context.TurnQueueParticipants.SingleAsync()).Status = TurnQueueParticipantStatus.Pending;
            await context.SaveChangesAsync();
        }

        await AssertRefusedAsync(BattleSplitRules.NOT_YOUR_TURN_MESSAGE, Part(null, 501), Part(MoveDirection.East, 502));
    }

    [Test, Description("The parts have to be the whole group, so a Unit left out is not split off by accident.")]
    public async Task ShouldRefuseWhenAUnitIsLeftOutAsync()
    {
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2), BuildPiece(3));

        await AssertRefusedAsync(_CHANGED_MESSAGE, Part(null, 501), Part(MoveDirection.East, 502));
    }

    [TestCaseSource(nameof(_malformedSplits)), Description("Exactly one part stays, there are at least two, none is empty, and no Unit is in them twice over.")]
    public async Task ShouldRefuseAMalformedSplitAsync(params BattleSplitPart[] parts)
    {
        await AddPiecesAsync(BuildPiece(1), BuildPiece(2));

        await AssertRefusedAsync(expectedError: null, parts);
    }

    [Test, Description("Another Player's Force cannot be split.")]
    public async Task ShouldForbidSplittingAnotherPlayersForceAsync()
    {
        await AddPiecesAsync(BuildPiece(1, playerId: _OTHER_PLAYER_ID), BuildPiece(2, playerId: _OTHER_PLAYER_ID));

        ServiceResultBase result = await SplitAsync(Part(null, 501), Part(MoveDirection.East, 502));

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
    }

    private static int TileId(int x, int y) => _FIRST_TILE_ID + (y * _MAP_SIZE) + x;

    private static BattleSplitPart Part(MoveDirection? direction, params int[] battleUnitIds) => CutPart(direction, [.. battleUnitIds.Select(id => (id, _UNIT_SIZE))]);

    private static BattleSplitPart CutPart(MoveDirection? direction, params (int BattleUnitId, int Size)[] pieces)
    {
        return new BattleSplitPart { Pieces = [.. pieces.Select(piece => new BattleSplitPiece { BattleUnitId = piece.BattleUnitId, Size = piece.Size })], Direction = direction };
    }

    /// <summary>Adds a template with an organisation of its own.</summary>
    private static void AddTemplate(AscendantEmpireContext context, int id, string name, MovementClass movementClass, LeadershipModel leadershipModel)
    {
        context.Tags.Add(new Tag { Id = id, Code = name, DisplayName = name, TagType = TagType.MilitaryOrganisationalGroup, LeadershipModel = leadershipModel });
        context.UnitTemplates.Add(new UnitTemplate { Id = id, DisplayName = name, MapImagePath = "unit.png", BodyComponentId = 1 });
        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = id,
            DisplayName = name,
            MapImagePath = "unit.png",
            BodyComponentId = 1,
            MovementClass = movementClass,
            OrganisationTagId = id,
            BattlefieldMovementPoints = _FULL_MOVEMENT,
            TotalSight = 1_000
        });
    }

    private static BattleUnit BuildPiece(
        int unitId,
        int x = 7,
        bool isDeployed = true,
        int? groupNumber = null,
        int? commandId = _COMMAND_ID,
        int playerId = _PLAYER_ID,
        int templateId = _SPEARMAN_ID,
        long movement = _FULL_MOVEMENT,
        int size = _UNIT_SIZE,
        int healthy = _UNIT_SIZE,
        int injured = 0)
    {
        return new BattleUnit
        {
            Id = unitId + 500,
            BattleId = _BATTLE_ID,
            BattleGroupNumber = groupNumber,
            BattleMapTileId = isDeployed ? TileId(x, 7) : null,
            Size = size,
            HealthyCount = healthy,
            InjuredCount = injured,
            BattleMovementRemaining = movement,
            UnitInstance = TestUnits.WithCommand(
                new UnitInstance
                {
                    Id = unitId,
                    GameId = _GAME_ID,
                    PlayerId = playerId,
                    BattleId = _BATTLE_ID,
                    UnitTemplateId = templateId,
                    InitialStrength = size,
                    HealthyCount = healthy,
                    InjuredCount = injured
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

    private async Task SetGroundAsync(int tileId, BattleMapBiomeType ground)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        (await context.BattleMap.SingleAsync(tile => tile.Id == tileId)).BattleMapBiomeTypeId = ground;
        await context.SaveChangesAsync();
    }

    private Task<ServiceResultBase> SplitAsync(params BattleSplitPart[] parts)
    {
        ICoalitionResolver coalitionResolver = Substitute.For<ICoalitionResolver>();
        coalitionResolver.ResolveAsync(default!, default, default).ReturnsForAnyArgs(SoloCoalitions.From([_PLAYER_ID, _OTHER_PLAYER_ID]));

        SplitBattleForceHandler handler = new(
            NullLogger<SplitBattleForceHandler>.Instance,
            DbFactory,
            new BattleMapTerrainReader(NullLogger<BattleMapTerrainReader>.Instance, _treeReader),
            new BattleWitnessReader(coalitionResolver, TestGameSettings.Create()),
            new BattleMovementWriter(NullLogger<BattleMovementWriter>.Instance, _playerTurnService),
            TestOrganisations.CreateMediator());

        return handler.Handle(new SplitBattleForceRequest(_GAME_ID, _PLAYER_ID, parts), CancellationToken.None);
    }

    /// <summary>Checks that the split fails, for this reason alone if one is given, and changes nothing.</summary>
    private async Task AssertRefusedAsync(string? expectedError, params BattleSplitPart[] parts)
    {
        var before = await ReadPiecesAsync();

        ServiceResultBase result = await SplitAsync(parts);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(result.Errors, expectedError is null ? Is.Not.Empty : Is.EqualTo(new[] { expectedError }));
            Assert.That(await ReadPiecesAsync(), Is.EqualTo(before));
            Assert.That(await context.BattleMovementHistory.AnyAsync(), Is.False);
        }
    }

    private async Task<(int Id, int? TileId, int? GroupNumber, long Movement)[]> ReadPiecesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return
        [
            .. (await context.BattleUnits.AsNoTracking().OrderBy(piece => piece.Id).ToListAsync())
                .Select(piece => (piece.Id, piece.BattleMapTileId, piece.BattleGroupNumber, piece.BattleMovementRemaining))
        ];
    }
}
