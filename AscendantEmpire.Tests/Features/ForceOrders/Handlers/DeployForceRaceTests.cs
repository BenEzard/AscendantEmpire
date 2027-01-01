using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.ForceOrders.SplitBattleForce;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Tests.Features.Maps.BattleMaps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests what happens when a Force is deployed at the same moment as another request changes the Battle.
/// </summary>
/// <remarks>
/// On SQL Server because the guards rely on <c>rowversion</c>, which the in-memory provider never changes, and on a refused save writing nothing.
/// </remarks>
[TestFixture]
internal class DeployForceRaceTests : GameSqlServerTestBase
{
    private const int _SIZE = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE;
    private const int _FIRST_TILE_ID = 10_000;

    private int _gameId;
    private int _playerId;
    private BattleUnit[] _pieces = null!;

    [SetUp]
    public async Task SetUpBattleAsync()
    {
        await SeedGameAsync(mapWidth: 4, mapHeight: 4, numberOfPlayers: 2);

        ServiceResult<int> setupResult = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Race Game", NumberOfPlayers: 2, BattleMapSize: _SIZE, GenerationSeed: 7),
            CancellationToken.None);

        Assert.That(setupResult.HasSucceeded, Is.True, () => string.Join("; ", setupResult.Errors));

        _gameId = setupResult.SuccessValue;
        await AddBattleAsync();
    }

    [Test, Description("Both requests find the tile free, but only the first to save gets it.")]
    public async Task ShouldRefuseTheSecondOfTwoForcesDroppedOnOneTileAsync()
    {
        ServiceResultBase? first = null;
        var factory = new RacingDbContextFactory(DbFactory, async () => first = await DeployAsync(_pieces[0], DbFactory));

        ServiceResultBase second = await DeployAsync(_pieces[1], factory);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first?.HasSucceeded, Is.True);
            Assert.That(second.HasSucceeded, Is.False);
            Assert.That(await verify.BattleUnits.Where(piece => piece.BattleMapTileId != null).Select(piece => piece.Id).ToArrayAsync(), Is.EqualTo(new[] { _pieces[0].Id }));
        }
    }

    [Test, Description("A Force stepping onto a tile loses it to one deployed there first, and stays where it was.")]
    public async Task ShouldRefuseAStepOntoATileDeployedToMeanwhileAsync()
    {
        await DeployAsync(_pieces[0], DbFactory);
        ServiceResultBase steppedAway = await StepAsync(_pieces[0], MoveDirection.East, DbFactory);

        ServiceResultBase? deployed = null;
        var factory = new RacingDbContextFactory(DbFactory, async () => deployed = await DeployAsync(_pieces[1], DbFactory));

        ServiceResultBase steppedBack = await StepAsync(_pieces[0], MoveDirection.West, factory);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        int?[] tileIds = await verify.BattleUnits.OrderBy(piece => piece.Id).Select(piece => piece.BattleMapTileId).ToArrayAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(steppedAway.HasSucceeded, Is.True, () => string.Join("; ", steppedAway.Errors));
            Assert.That(deployed?.HasSucceeded, Is.True);
            Assert.That(steppedBack.Errors, Is.EqualTo(new[] { "The battle has changed since you gave this order, so the force was not moved. Try again." }));
            Assert.That(await verify.BattleMovementHistory.CountAsync(), Is.EqualTo(1), "Only the step that was made is recorded.");
            Assert.That(tileIds, Is.EqualTo(new int?[] { _FIRST_TILE_ID + (5 * _SIZE) + 3, _FIRST_TILE_ID + (5 * _SIZE) + 2 }));
        }
    }

    [Test, Description("A Force deployed while it is being regrouped stays where it was put, and is not also left waiting.")]
    public async Task ShouldKeepAForceDeployedWhenItIsRegroupedMeanwhileAsync()
    {
        int unitId = _pieces[0].UnitInstanceId;
        ServiceResultBase? deployed = null;
        var factory = new RacingDbContextFactory(DbFactory, async () => deployed = await DeployAsync(_pieces[0], DbFactory));

        ServiceResultBase regrouped = await new SetBattleGroupsHandler(NullLogger<SetBattleGroupsHandler>.Instance, factory, Substitute.For<IMediator>())
            .Handle(new SetBattleGroupsRequest(_gameId, _playerId, [new BattleGroup { Pieces = [new BattleGroupPiece { UnitInstanceId = unitId, Size = 50 }] }]), CancellationToken.None);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(deployed?.HasSucceeded, Is.True);
            Assert.That(regrouped.HasSucceeded, Is.False);
            Assert.That(await verify.BattleUnits.Where(piece => piece.UnitInstanceId == unitId).Select(piece => piece.BattleMapTileId != null).ToArrayAsync(), Is.EqualTo(new[] { true }));
        }
    }

    [Test, Description("A split sent twice happens once, so nobody pays for it twice and no troops are cut out twice.")]
    public async Task ShouldRefuseTheSameSplitSentTwiceAsync()
    {
        int[] unitIds = [.. _pieces.Select(piece => piece.UnitInstanceId)];

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            int campaignTileId = await context.Battles.Where(battle => battle.GameId == _gameId).Select(battle => battle.CampaignMapTileId).SingleAsync();
            Command command = new() { GameId = _gameId, OwnerPlayerId = _playerId, CampaignMapTileId = campaignTileId };
            context.Commands.Add(command);
            await context.SaveChangesAsync();

            await context.UnitInstances.Where(unit => unitIds.Contains(unit.Id)).ExecuteUpdateAsync(set => set.SetProperty(unit => unit.CommandId, (int?)command.Id));
            await context.Tags.Where(tag => tag.LeadershipModel == LeadershipModel.Unled).ExecuteUpdateAsync(set => set.SetProperty(tag => tag.LeadershipModel, LeadershipModel.Commissioned));
        }

        ServiceResultBase deployed = await new DeployForceHandler(NullLogger<DeployForceHandler>.Instance, DbFactory)
            .Handle(new DeployForceRequest(_gameId, _playerId, [_pieces[0].Id, _pieces[1].Id], X: 2, Y: 5), CancellationToken.None);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await context.BattleUnits.ExecuteUpdateAsync(set => set.SetProperty(piece => piece.BattleMovementRemaining, 6_000));
        }

        ServiceResultBase? first = null;
        var factory = new RacingDbContextFactory(DbFactory, async () => first = await SplitAsync(DbFactory));

        ServiceResultBase second = await SplitAsync(factory);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(deployed.HasSucceeded, Is.True, () => string.Join("; ", deployed.Errors));
            Assert.That(first?.HasSucceeded, Is.True, () => string.Join("; ", first!.Errors));
            Assert.That(second.Errors, Is.EqualTo(new[] { "The battle has changed since you gave this order, so the force was not split. Try again." }));
            Assert.That((await verify.BattleUnits.ToArrayAsync()).Select(piece => (piece.Size, piece.HealthyCount, piece.BattleMovementRemaining)), Is.EquivalentTo(new[] { (40, 40, 5_000L), (10, 10, 4_000L), (50, 50, 4_000L) }));
            Assert.That(await verify.BattleMovementHistory.CountAsync(), Is.EqualTo(2));
        }
    }

    /// <summary>Cuts 10 out of the first piece and sends them East with the second.</summary>
    private Task<ServiceResultBase> SplitAsync(IDbContextFactory<AscendantEmpireContext> factory)
    {
        BattleSplitPart[] parts =
        [
            new() { Pieces = [new BattleSplitPiece { BattleUnitId = _pieces[0].Id, Size = 40 }] },
            new() { Pieces = [new BattleSplitPiece { BattleUnitId = _pieces[0].Id, Size = 10 }, new BattleSplitPiece { BattleUnitId = _pieces[1].Id, Size = 50 }], Direction = MoveDirection.East }
        ];
        (BattleMapTerrainReader terrainReader, BattleWitnessReader witnessReader, BattleMovementWriter movementWriter) = BuildMovementServices(factory);

        return new SplitBattleForceHandler(NullLogger<SplitBattleForceHandler>.Instance, factory, terrainReader, witnessReader, movementWriter, TestOrganisations.CreateMediator())
            .Handle(new SplitBattleForceRequest(_gameId, _playerId, parts), CancellationToken.None);
    }

    private Task<ServiceResultBase> DeployAsync(BattleUnit piece, IDbContextFactory<AscendantEmpireContext> factory)
    {
        return new DeployForceHandler(NullLogger<DeployForceHandler>.Instance, factory).Handle(new DeployForceRequest(_gameId, _playerId, [piece.Id], X: 2, Y: 5), CancellationToken.None);
    }

    private Task<ServiceResultBase> StepAsync(BattleUnit piece, MoveDirection direction, IDbContextFactory<AscendantEmpireContext> factory)
    {
        (BattleMapTerrainReader terrainReader, BattleWitnessReader witnessReader, BattleMovementWriter movementWriter) = BuildMovementServices(factory);

        return new StepBattleForceHandler(NullLogger<StepBattleForceHandler>.Instance, factory, terrainReader, witnessReader, movementWriter)
            .Handle(new StepBattleForceRequest(_gameId, _playerId, piece.Id, direction), CancellationToken.None);
    }

    private static (BattleMapTerrainReader TerrainReader, BattleWitnessReader WitnessReader, BattleMovementWriter MovementWriter) BuildMovementServices(IDbContextFactory<AscendantEmpireContext> factory)
    {
        BattleMapTerrainReader terrainReader = new(
            NullLogger<BattleMapTerrainReader>.Instance,
            new BattleMapTreeReader(NullLogger<BattleMapTreeReader>.Instance, new MapResourceRegenerationReader()));

        return (
            terrainReader,
            new BattleWitnessReader(new SoloCoalitionResolver(), TestGameSettings.Create()),
            new BattleMovementWriter(NullLogger<BattleMovementWriter>.Instance, new PlayerTurnService(NullLogger<PlayerTurnService>.Instance, factory)));
    }

    /// <summary>Starts a Battle on its Player's turn, with two lone Units waiting in the west.</summary>
    private async Task AddBattleAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        _playerId = await context.Players.Where(player => player.GameId == _gameId).MinAsync(player => player.Id);
        int templateId = await context.UnitTemplates.Where(template => template.Code == "SETTLER").Select(template => template.Id).SingleAsync();
        int campaignTileId = await context.CampaignMaps.Where(tile => tile.GameId == _gameId).MinAsync(tile => tile.CampaignMapId);

        BattleMapIndex index = new() { CampaignMapId = campaignTileId, BattleMapOffsetId = _FIRST_TILE_ID, GenerationStatus = MapCreationStatus.Complete };
        Battle battle = new() { GameId = _gameId, CampaignMapTileId = campaignTileId, CommencedAtRoundNumber = 1, RowVersion = [] };

        context.AddRange(index, battle);
        await context.SaveChangesAsync();

        context.BattleMap.AddRange(BattleMapTestData.NewBattleTiles(index.Id, _FIRST_TILE_ID, _SIZE));
        TurnQueue queue = new()
        {
            GameId = _gameId,
            QueueType = TurnQueueType.Battle,
            BattleId = battle.Id,
            CurrentRoundNumber = 1,
            RowVersion = [],
            TurnQueueParticipants = [new TurnQueueParticipant { PlayerId = _playerId, TurnOrder = 1, IsActiveInLane = true, Status = TurnQueueParticipantStatus.TakingTurn, RowVersion = [] }]
        };

        context.PlayerTurns.Add(new PlayerTurn { TurnQueue = queue, PlayerId = _playerId, RoundNumber = 1, StartedAt = DateTimeOffset.UtcNow });

        _pieces =
        [
            .. Enumerable.Range(0, 2).Select(_ => new BattleUnit
            {
                BattleId = battle.Id,
                Size = 50,
                HealthyCount = 50,
                BattleMovementRemaining = 6_000,
                UnitInstance = TestUnits.WithCommand(new UnitInstance
                {
                    GameId = _gameId,
                    PlayerId = _playerId,
                    PopulationAssetId = _civiliansAssetId,
                    NationalityPlayerId = _playerId,
                    CampaignMapTileId = campaignTileId,
                    BattleId = battle.Id,
                    DeploymentArea = BattleDeploymentArea.West,
                    UnitTemplateId = templateId,
                    InitialStrength = 50,
                    HealthyCount = 50
                })
            })
        ];

        context.BattleUnits.AddRange(_pieces);
        await context.SaveChangesAsync();
    }
}
