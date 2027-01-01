using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.ForceOrders.Activities;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Maps.TileAssets.Services;
using AscendantEmpire.Application.Features.Structures.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.ForceOrders.CancelForceActivity;
using AscendantEmpire.BackendContracts.ForceOrders.SettleForce;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="CancelForceActivityHandler"/> cancelling the one activity there is, <see cref="SettlementConstructionActivity"/>.
/// </summary>
/// <remarks>
/// On the containerised tier: the cancellation runs in an explicit transaction, the lifecycle writer allocates its sequence with raw SQL, and the foreign keys, the
/// name index and the tile's slot index are what prove the Settlement is really out of the way. Settlements are founded by the real <see cref="SettleForceHandler"/>.
/// </remarks>
[TestFixture]
internal class CancelForceActivityHandlerTests : GameSqlServerTestBase
{
    private const int _VILLAGE_FOUNDER_SIZE = 100;
    private const int _CAMP_SIZE = 25;
    private const long _STARTING_MOVEMENT = 2_000;
    private const string _VILLAGE_NAME = "Riverhold";

    private int _gameId;
    private int _playerId;
    private int _otherPlayerId;
    private int _tileId;
    private int _settlerTemplateId;
    private int _playerTurnId;

    private ICampaignTurnService _campaignTurnService = null!;
    private StructureLifecycleWriter _structureLifecycleWriter = null!;

    [SetUp]
    public async Task SetUpGameAsync()
    {
        await SeedGameAsync(mapWidth: 4, mapHeight: 4, numberOfPlayers: 2);

        ServiceResult<int> setupResult = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Cancel Activity Game", NumberOfPlayers: 2, BattleMapSize: 50, GenerationSeed: null),
            CancellationToken.None);

        Assert.That(setupResult.HasSucceeded, Is.True, () => string.Join("; ", setupResult.Errors));

        _gameId = setupResult.SuccessValue;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            int[] playerIds = await context.Players.Where(p => p.GameId == _gameId).OrderBy(p => p.Id).Select(p => p.Id).ToArrayAsync();

            _playerId = playerIds[0];
            _otherPlayerId = playerIds[1];
            _tileId = await context.CampaignMaps.Where(t => t.GameId == _gameId).OrderBy(t => t.CampaignMapId).Select(t => t.CampaignMapId).FirstAsync();
            _settlerTemplateId = await context.UnitTemplates.Where(t => t.Code == "SETTLER").Select(t => t.Id).SingleAsync();

            context.Structures.AddRange(BuildStructureKind("village", "Village"), BuildStructureKind("camp", "Camp"));
            await context.SaveChangesAsync();
        }

        _structureLifecycleWriter = new StructureLifecycleWriter(NullLogger<StructureLifecycleWriter>.Instance, BuildPlayerTurnService());
        _campaignTurnService = Substitute.For<ICampaignTurnService>();

        _playerTurnId = await OpenFirstPlayerTurnAsync(_gameId);
        ItIsTheTurnOf(_playerId, _playerTurnId);
    }

    [Test, Description("Abandoning a village deletes the settlement, takes its structure off the map as abandoned, and frees the builder with the movement it had.")]
    public async Task ShouldRemoveTheSettlementAndFreeItsBuilderAsync()
    {
        int settlerId = await SeedSettlerAsync(_VILLAGE_FOUNDER_SIZE);
        SettleForceResult founded = await FoundAsync(settlerId, SettlementTier.Village, _VILLAGE_NAME);

        ServiceResult<CancelForceActivityResult> result = await CancelAsync(settlerId);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        StructureInstance structure = await context.StructureInstances.AsNoTracking().SingleAsync(s => s.Id == founded.StructureInstanceId);
        UnitInstance settler = await context.UnitInstances.AsNoTracking().SingleAsync(u => u.Id == settlerId);
        StructureHistoryEventType[] events = await context.StructureHistory
            .Where(row => row.StructureInstanceId == founded.StructureInstanceId)
            .OrderBy(row => row.TurnSequence)
            .Select(row => row.EventType)
            .ToArrayAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await context.Settlements.AnyAsync(s => s.GameId == _gameId), Is.False);
            Assert.That(structure.RemovedOnTurnId, Is.EqualTo(_playerTurnId));
            Assert.That(events, Is.EqualTo(new[] { StructureHistoryEventType.Founded, StructureHistoryEventType.Abandoned }));
            Assert.That(settler.BuildingStructureInstanceId, Is.Null);
            Assert.That(settler.CampaignMovementRemaining, Is.EqualTo(_STARTING_MOVEMENT));
            Assert.That(result.SuccessValue!.CampaignMovementRemaining, Is.EqualTo(2m));
            Assert.That(result.SuccessValue.Message, Is.EqualTo("Construction of the village was abandoned."));
        }
    }

    [Test, Description("The abandoned structure is only soft-deleted, so this pins that neither it nor the old name stops the same village being founded again on the tile.")]
    public async Task ShouldLeaveTheTileAndTheNameFreeToUseAgainAsync()
    {
        int settlerId = await SeedSettlerAsync(_VILLAGE_FOUNDER_SIZE);
        SettleForceResult first = await FoundAsync(settlerId, SettlementTier.Village, _VILLAGE_NAME);

        ServiceResult<CancelForceActivityResult> result = await CancelAsync(settlerId);
        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        SettleForceResult second = await FoundAsync(settlerId, SettlementTier.Village, _VILLAGE_NAME);

        Assert.That(second.StructureInstanceId, Is.Not.EqualTo(first.StructureInstanceId));
    }

    [Test, Description("A builder split off this Turn loses its movement and stays its own force, so founding and cancelling a camp is no cheaper than Split Force.")]
    public async Task ShouldSpendTheMovementOfABuilderThatSplitOffThisTurnAsync()
    {
        int founderId = await SeedSettlerAsync(_VILLAGE_FOUNDER_SIZE);
        SettleForceResult founded = await FoundAsync(founderId, SettlementTier.Camp);
        int builderId = await GetBuilderIdAsync(founded.StructureInstanceId);

        ServiceResult<CancelForceActivityResult> result = await CancelAsync(builderId);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance builder = await context.UnitInstances.AsNoTracking().SingleAsync(u => u.Id == builderId);
        UnitInstance founder = await context.UnitInstances.AsNoTracking().SingleAsync(u => u.Id == founderId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(builder.CampaignMovementRemaining, Is.Zero);
            Assert.That(builder.HealthyCount, Is.EqualTo(_CAMP_SIZE));
            Assert.That(founder.HealthyCount, Is.EqualTo(_VILLAGE_FOUNDER_SIZE - _CAMP_SIZE), "The builder does not merge back.");
            Assert.That(founder.CampaignMovementRemaining, Is.EqualTo(_STARTING_MOVEMENT));
        }
    }

    [Test, Description("A force that became the camp's builder whole split nothing off, so it keeps its movement like a village's founder.")]
    public async Task ShouldKeepTheMovementOfAFounderThatDidNotSplitAsync()
    {
        int founderId = await SeedSettlerAsync(_CAMP_SIZE);
        await FoundAsync(founderId, SettlementTier.Camp);

        ServiceResult<CancelForceActivityResult> result = await CancelAsync(founderId);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
        Assert.That(result.SuccessValue!.CampaignMovementRemaining, Is.EqualTo(2m));
    }

    [Test, Description("The movement penalty is only for the Turn of the split, so a split-off builder cancelled on a later Turn can act as normal.")]
    public async Task ShouldKeepTheMovementOfASplitOffBuilderOnALaterTurnAsync()
    {
        int founderId = await SeedSettlerAsync(_VILLAGE_FOUNDER_SIZE);
        SettleForceResult founded = await FoundAsync(founderId, SettlementTier.Camp);
        int builderId = await GetBuilderIdAsync(founded.StructureInstanceId);

        ItIsTheTurnOf(_playerId, await OpenNextPlayerTurnAsync());

        ServiceResult<CancelForceActivityResult> result = await CancelAsync(builderId);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
        Assert.That(result.SuccessValue!.CampaignMovementRemaining, Is.EqualTo(2m));
    }

    [Test, Description("A force doing nothing has nothing to cancel, so a request that bypasses the toolbar is refused.")]
    public async Task ShouldRefuseAForceWithNoActivityAsync()
    {
        int settlerId = await SeedSettlerAsync(_VILLAGE_FOUNDER_SIZE);

        ServiceResult<CancelForceActivityResult> result = await CancelAsync(settlerId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(Application.Common.ServiceResultStatus.GenericError));
        }
    }

    [Test, Description("A force that is not in this game is not-found, keeping it distinguishable from one the caller may not touch.")]
    public async Task ShouldReturnNotFoundForAMissingForceAsync()
    {
        ServiceResult<CancelForceActivityResult> result = await CancelAsync(int.MaxValue);

        Assert.That(result.StatusCode, Is.EqualTo(Application.Common.ServiceResultStatus.NotFound));
    }

    [Test, Description("A player cannot abandon another player's settlement, and the attempt leaves it standing.")]
    public async Task ShouldRefuseAForceTheCallerDoesNotOwnAsync()
    {
        int settlerId = await SeedSettlerAsync(_VILLAGE_FOUNDER_SIZE);
        await FoundAsync(settlerId, SettlementTier.Village, _VILLAGE_NAME);

        ServiceResult<CancelForceActivityResult> result = await CancelAsync(settlerId, _otherPlayerId);

        await AssertForbiddenAndStillBuildingAsync(result, settlerId);
    }

    [Test, Description("The toolbar does not check whose Turn it is, so the write path has to.")]
    public async Task ShouldRefuseOutsideThePlayersOwnTurnAsync()
    {
        int settlerId = await SeedSettlerAsync(_VILLAGE_FOUNDER_SIZE);
        await FoundAsync(settlerId, SettlementTier.Village, _VILLAGE_NAME);

        ItIsTheTurnOf(_otherPlayerId, _playerTurnId);

        ServiceResult<CancelForceActivityResult> result = await CancelAsync(settlerId);

        await AssertForbiddenAndStillBuildingAsync(result, settlerId);
    }

    private async Task AssertForbiddenAndStillBuildingAsync(ServiceResult<CancelForceActivityResult> result, int unitInstanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(Application.Common.ServiceResultStatus.Forbidden));
            Assert.That(await context.UnitInstances.AnyAsync(u => u.Id == unitInstanceId && u.BuildingStructureInstanceId != null), Is.True);
        }
    }

    private PlayerTurnService BuildPlayerTurnService()
    {
        return new PlayerTurnService(NullLogger<PlayerTurnService>.Instance, DbFactory);
    }

    private void ItIsTheTurnOf(int playerId, int playerTurnId)
    {
        _campaignTurnService
            .GetCurrentCampaignTurnAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(new CurrentCampaignTurn
            {
                PlayerId = playerId,
                PlayerTurnId = playerTurnId,
                CurrentRoundNumber = 1,
                FactionName = "Somebody"
            }));
    }

    /// <summary>Opens a second Turn to stand in for the Player's next one. Whose it is does not matter, since the current Turn is substituted.</summary>
    private async Task<int> OpenNextPlayerTurnAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int queueId = await context.PlayerTurns.Where(t => t.Id == _playerTurnId).Select(t => t.TurnQueueId).SingleAsync();
        ServiceResult<int> result = await BuildPlayerTurnService().OpenPlayerTurnAsync(context, queueId, _otherPlayerId, 1);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue;
    }

    private async Task<ServiceResult<CancelForceActivityResult>> CancelAsync(int unitInstanceId, int? playerId = null)
    {
        var contextBuilder = new ForceActionContextBuilder(
            DbFactory,
            new TakeableMapResourceReader(NullLogger<TakeableMapResourceReader>.Instance),
            new ForceCarryingCapacityReader(new PlayerCarryingCapacityReader()),
            new TileAssetReader(),
            new SpottedForceReader(),
            new PlayerRelationshipReader(),
            Substitute.For<IContactReachReader>(),
            Substitute.For<IMediator>());

        var handler = new CancelForceActivityHandler(
            NullLogger<CancelForceActivityHandler>.Instance,
            DbFactory,
            new OwnCampaignTurnService(NullLogger<OwnCampaignTurnService>.Instance, _campaignTurnService),
            contextBuilder,
            [new SettlementConstructionActivity(_structureLifecycleWriter)]);

        return await handler.Handle(new CancelForceActivityRequest(_gameId, playerId ?? _playerId, unitInstanceId), CancellationToken.None);
    }

    private async Task<SettleForceResult> FoundAsync(int unitInstanceId, SettlementTier tier, string? name = null)
    {
        var contextActionService = Substitute.For<IForceContextActionService>();

        contextActionService
            .EvaluateActionAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<ForceActionType>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<ForceActionAvailability>.Succeed(ForceActionAvailability.Available()));

        var provisioningService = new AssetBankProvisioningService(
            NullLogger<AssetBankProvisioningService>.Instance,
            new AssetNetworkConnectivityService(NullLogger<AssetNetworkConnectivityService>.Instance));

        var handler = new SettleForceHandler(
            NullLogger<SettleForceHandler>.Instance,
            DbFactory,
            new OwnCampaignTurnService(NullLogger<OwnCampaignTurnService>.Instance, _campaignTurnService),
            contextActionService,
            new ForceLifecycleWriter(NullLogger<ForceLifecycleWriter>.Instance, BuildPlayerTurnService(), provisioningService),
            _structureLifecycleWriter,
            Substitute.For<ISpottingService>());

        ServiceResult<SettleForceResult> result = await handler.Handle(new SettleForceRequest(_gameId, _playerId, unitInstanceId, tier, name), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    private async Task<int> GetBuilderIdAsync(int structureInstanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.UnitInstances.Where(u => u.BuildingStructureInstanceId == structureInstanceId).Select(u => u.Id).SingleAsync();
    }

    private async Task<int> SeedSettlerAsync(int healthyCount)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance settler = TestUnits.WithCommand(new UnitInstance
        {
            GameId = _gameId,
            PlayerId = _playerId,
            PopulationAssetId = _civiliansAssetId,
            NationalityPlayerId = _playerId,
            CampaignMapTileId = _tileId,
            UnitTemplateId = _settlerTemplateId,
            InitialStrength = healthyCount,
            HealthyCount = healthyCount,
            InjuredCount = 0,
            CampaignMovementRemaining = _STARTING_MOVEMENT
        });

        context.UnitInstances.Add(settler);
        await context.SaveChangesAsync();

        return settler.Id;
    }

    private static Structure BuildStructureKind(string code, string name)
    {
        return new Structure
        {
            Code = code,
            Name = name,
            RecordTypeId = (int)Domain.Enums.RecordType.Structure,
            RequiresSlotType = TileSlotType.Primary,
            AllowedPositions = PositionOnTile.WholeTile,
            CanBeBuiltOnCampaignMap = true,
            CanBeBuiltOnBattleMap = false,
            DualMapBuildTrigger = false,
            BuildPointsRequired = 200_000,
            SightRange = 1,
            SightDirection = DetectionDirection.FullRadius,
            Asserts = StructureAssertion.Owned,
            MapImagePath = "fire_40px.png",
            FullImagePath = "fire_40px.png"
        };
    }
}
