using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="SettlementCompletionService"/>: what a Settlement is given when its Structure is finished, and what a construction site is not.
/// </summary>
/// <remarks>
/// In-memory, with the real provisioning, resolver and connectivity services, because the order they are saved and run in is what this service is for. The transaction it
/// needs is the caller's, and is covered by <c>SettleForceHandlerTests</c> on SQL Server.
/// </remarks>
[TestFixture]
internal class SettlementCompletionServiceTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 7;
    private const int _MAP_OFFSET_ID = 1_000;
    private const int _MAP_SIZE = 8;

    private const int _VILLAGE_ID = 10;
    private const int _SECOND_VILLAGE_ID = 11;
    private const int _CAMP_ID = 20;

    private const int _COMPLETED_ON_TURN_ID = 2;
    private const int _COMPLETED_ON_ROUND = 5;

    private const int _ASSET_ID = 30;

    // A captive cohort rather than civilians, so a segment written with hard-coded values would show.
    private const int _PEOPLE_ASSET_ID = 40;
    private const int _NATIONALITY_PLAYER_ID = 8;
    private const int _CONTROLLED_SINCE_ROUND = 3;

    private SettlementCompletionService _service = null!;

    [SetUp]
    public async Task SetUpServiceAsync()
    {
        var connectivityService = new AssetNetworkConnectivityService(NullLogger<AssetNetworkConnectivityService>.Instance);

        _service = new SettlementCompletionService(
            new AssetBankProvisioningService(NullLogger<AssetBankProvisioningService>.Instance, connectivityService),
            new CampParentResolver(NullLogger<CampParentResolver>.Instance),
            connectivityService,
            new AssetBankCreditService(new AssetBankCapacityService(NullLogger<AssetBankCapacityService>.Instance), NullLogger<AssetBankCreditService>.Instance),
            NullLogger<SettlementCompletionService>.Instance);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase buildingsResult = await new UpsertBuildingsHandler(NullLogger<UpsertBuildingsHandler>.Instance, context)
            .Handle(new UpsertBuildingsRequest(BuildingSeedData.Build()), CancellationToken.None);

        Assert.That(buildingsResult.HasSucceeded, Is.True, () => string.Join("; ", buildingsResult.Errors));

        context.Assets.Add(new Asset
        {
            Id = _ASSET_ID,
            Code = "Test.Grain",
            DisplayName = "Grain",
            IconPath = "grain.png",
            IsGradedAsset = false,
            SortOrder = 10,
            StorageClassId = 1
        });

        context.GameIndex.Add(new GameIndex
        {
            Id = _GAME_ID,
            CampaignMapIndexId = 1,
            GameName = "Settlement Opening Test",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 1,
            BattleMapSize = 50,
            CampaignMapOffsetId = _MAP_OFFSET_ID,
            MapWidth = _MAP_SIZE,
            MapHeight = _MAP_SIZE,
            HorizontalWrap = false,
            VerticalWrap = false
        });

        await context.SaveChangesAsync();
    }

    [TestCase(SettlementTier.Village, Description = "A finished village gets an empty, keyed bank, so anything it builds can have a cost.")]
    [TestCase(SettlementTier.Camp, Description = "A finished camp gets its own bank too, because the first settlement of a game is a camp and has to bank somewhere.")]
    public async Task ShouldGiveAFinishedSettlementItsBankAsync(SettlementTier tier)
    {
        await SeedSettlementAsync(_VILLAGE_ID, tier, x: 0);

        await SetUpAsync(_VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        AssetBank bank = await context.AssetBanks.AsNoTracking().SingleAsync();
        Settlement settlement = await context.Settlements.AsNoTracking().SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bank.PlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(bank.SettlementId, Is.EqualTo(_VILLAGE_ID));
            Assert.That(bank.NetworkKey, Is.Not.EqualTo(Guid.Empty));
            Assert.That(await context.AssetBankBalances.AnyAsync(), Is.False, "Nothing seeds a starting quantity.");
            Assert.That(settlement.ParentSettlementId, Is.Null, "There is nothing else standing to feed.");
        }
    }

    [Test, Description("A camp finished beside a finished village is given it to feed and shares its network, which is what lets the per-Turn delivery run.")]
    public async Task ShouldAttachACampToAVillageAlreadyCompleteAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SetUpAsync(_VILLAGE_ID);
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);

        await SetUpAsync(_CAMP_ID);

        await AssertCampFeedsVillageAsync();
    }

    [Test, Description("A camp and a village finished in the same turn are joined, because both are saved before any parent is resolved.")]
    public async Task ShouldAttachACampToAVillageCompletedWithItAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);

        await SetUpAsync(_CAMP_ID, _VILLAGE_ID);

        await AssertCampFeedsVillageAsync();
    }

    [Test, Description("A camp finished beside a village still being built feeds nobody, and the site gets no bank from its neighbour finishing.")]
    public async Task ShouldNotAttachACampToAVillageStillUnderConstructionAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0, complete: false);
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);

        await SetUpAsync(_CAMP_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Settlement camp = await context.Settlements.AsNoTracking().SingleAsync(settlement => settlement.Id == _CAMP_ID);
        int?[] bankedSettlementIds = await context.AssetBanks.AsNoTracking().Select(bank => bank.SettlementId).ToArrayAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(camp.ParentSettlementId, Is.Null);
            Assert.That(bankedSettlementIds, Is.EqualTo(new int?[] { _CAMP_ID }));
        }
    }

    [Test, Description("A site founded while banks were still created at founding keeps the one it has rather than failing the turn over a second.")]
    public async Task ShouldKeepABankTheSettlementAlreadyHasAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.AssetBanks.Add(new AssetBank { Id = 99, PlayerId = _PLAYER_ID, Kind = AssetBankKind.Settlement, SettlementId = _VILLAGE_ID, NetworkKey = Guid.NewGuid() });
            await seed.SaveChangesAsync();
        }

        await SetUpAsync(_VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That((await context.AssetBanks.AsNoTracking().SingleAsync()).Id, Is.EqualTo(99));
    }

    [Test, Description("A finished structure that is nobody's settlement, a watch tower say, is given nothing.")]
    public async Task ShouldIgnoreAStructureThatIsNobodysSettlementAsync()
    {
        await SetUpAsync(555);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.AssetBanks.AnyAsync(), Is.False);
    }

    [TestCase(SettlementTier.Village, Description = "A finished village's own tile opens its expansion order, numbered 1 and already harvested, so the Territory page starts from it.")]
    [TestCase(SettlementTier.Camp, Description = "A finished camp's own tile opens its expansion order too, because every tier harvests the ground it stands on.")]
    public async Task ShouldNumberTheSettlementsOwnTileFirstAndHarvestedWhenItCompletesAsync(SettlementTier tier)
    {
        await SeedSettlementAsync(_VILLAGE_ID, tier, x: 3);

        await SetUpAsync(_VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        SettlementExpansionTile tile = await context.SettlementExpansionTiles.AsNoTracking().SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tile.SettlementId, Is.EqualTo(_VILLAGE_ID));
            Assert.That(tile.CampaignMapId, Is.EqualTo(_MAP_OFFSET_ID + 3));
            Assert.That(tile.ExpansionOrder, Is.EqualTo(1));
            Assert.That(tile.Status, Is.EqualTo(SettlementExpansionStatus.Harvested));
        }
    }

    [Test, Description("A settlement whose own tile is already numbered keeps the one row, so completing it again can never break the order's uniqueness.")]
    public async Task ShouldNotNumberTheOwnTileTwiceWhenTheSettlementAlreadyHasItAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.SettlementExpansionTiles.Add(new SettlementExpansionTile { SettlementId = _VILLAGE_ID, CampaignMapId = _MAP_OFFSET_ID, ExpansionOrder = 1, Status = SettlementExpansionStatus.Harvested });
            await seed.SaveChangesAsync();
        }

        await SetUpAsync(_VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.SettlementExpansionTiles.CountAsync(), Is.EqualTo(1));
    }

    [TestCase(SettlementTier.Camp, BuildingSeedData.STORAGE_PIT_CODE, Description = "A finished camp is given a Storage Pit that is fully built and undamaged.")]
    [TestCase(SettlementTier.Village, BuildingSeedData.VILLAGE_CENTRE_CODE, Description = "A finished village is given a Village Centre that is fully built and undamaged.")]
    public async Task ShouldGiveAFinishedSettlementItsStorageBuildingAsync(SettlementTier tier, string expectedCode)
    {
        await SeedSettlementAsync(_VILLAGE_ID, tier, x: 0);

        await SetUpAsync(_VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        SettlementBuilding standing = await context.SettlementBuildings.AsNoTracking().Include(b => b.Building).SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(standing.SettlementId, Is.EqualTo(_VILLAGE_ID));
            Assert.That(standing.Building.Code, Is.EqualTo(expectedCode));
            Assert.That(standing.BuildPointsProgress, Is.EqualTo(standing.Building.BuildPointsRequired));
            Assert.That(standing.HitPoints, Is.EqualTo(standing.Building.MaxHitPoints));
        }
    }

    [Test, Description("Completing a settlement again leaves it the one storage building, because no index stops a second.")]
    public async Task ShouldNotGiveASettlementItsStorageBuildingTwiceAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await SetUpAsync(_VILLAGE_ID);
        await SetUpAsync(_VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.SettlementBuildings.CountAsync(), Is.EqualTo(1));
    }

    [Test, Description("An unseeded building catalogue fails the completion and names the seed to run, rather than leaving the settlement without its building for good.")]
    public async Task ShouldFailWhenTheStorageBuildingIsNotInTheCatalogueAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Buildings.RemoveRange(await context.Buildings.ToListAsync());
        await context.SaveChangesAsync();

        ServiceResultBase result = await _service.SetUpCompletedSettlementsAsync(context, _GAME_ID, _PLAYER_ID, [_VILLAGE_ID], [], []);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(string.Join("; ", result.Errors), Does.Contain(BuildingSeedData.VILLAGE_CENTRE_CODE).And.Contain("Buildings database seed"));
        }
    }

    [Test, Description("A builder's cargo stays in the settlement it built while there is room, rather than being levelled into the emptier banks around it as production is.")]
    public async Task ShouldBankTheBuildersCargoInItsOwnSettlementAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SetUpAsync(_VILLAGE_ID);
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);

        await SetUpWithCargoAsync(CargoOf(_CAMP_ID, RawCampPool() / 2), _CAMP_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadHeldAsync(_CAMP_ID), Is.EqualTo(RawCampPool() / 2));
            Assert.That(await ReadHeldAsync(_VILLAGE_ID), Is.Zero);
        }
    }

    [Test, Description("Cargo the new settlement has no room for goes to the network it joins, so a full camp does not destroy what its parent could store.")]
    public async Task ShouldSendCargoThatDoesNotFitToTheNetworkAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SetUpAsync(_VILLAGE_ID);
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);

        await SetUpWithCargoAsync(CargoOf(_CAMP_ID, RawCampPool() + 500), _CAMP_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadHeldAsync(_CAMP_ID), Is.EqualTo(RawCampPool()));
            Assert.That(await ReadHeldAsync(_VILLAGE_ID), Is.EqualTo(500));
        }
    }

    [Test, Description("Cargo with nowhere to go is lost without failing the completion, because an overfull camp must not stop a turn's construction.")]
    public async Task ShouldLoseCargoThatFitsNowhereAsync()
    {
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);

        await SetUpWithCargoAsync(CargoOf(_CAMP_ID, RawCampPool() + 500), _CAMP_ID);

        Assert.That(await ReadHeldAsync(_CAMP_ID), Is.EqualTo(RawCampPool()));
    }

    [Test, Description("Two settlements finished together each keep their own builder's cargo, so neither load is credited to the wrong bank.")]
    public async Task ShouldKeepEachBuildersCargoApartAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);

        await SetUpWithCargoAsync([.. CargoOf(_VILLAGE_ID, 3_000), .. CargoOf(_CAMP_ID, 1_000)], _VILLAGE_ID, _CAMP_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadHeldAsync(_VILLAGE_ID), Is.EqualTo(3_000));
            Assert.That(await ReadHeldAsync(_CAMP_ID), Is.EqualTo(1_000));
        }
    }

    [Test, Description("Cargo from the builder of a structure that is nobody's settlement is ignored rather than banked in a settlement finished beside it.")]
    public async Task ShouldIgnoreCargoForAStructureThatIsNobodysSettlementAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await SetUpWithCargoAsync(CargoOf(555, 1_000), _VILLAGE_ID, 555);

        Assert.That(await ReadHeldAsync(_VILLAGE_ID), Is.Zero);
    }

    [Test, Description("The builder's people become one segment in the new bank as the cohort they are, its injured arriving as the settlement's sick.")]
    public async Task ShouldWriteTheBuildersPeopleIntoTheNewBankAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await SetUpWithPeopleAsync([PeopleOf(_VILLAGE_ID, healthy: 80, injured: 20)], _VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        AssetBank bank = await context.AssetBanks.AsNoTracking().SingleAsync(b => b.SettlementId == _VILLAGE_ID);
        PopulationSegment segment = await context.PopulationSegments.AsNoTracking().SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(segment.AssetBankId, Is.EqualTo(bank.Id));
            Assert.That(segment.AssetId, Is.EqualTo(_PEOPLE_ASSET_ID));
            Assert.That(segment.NationalityPlayerId, Is.EqualTo(_NATIONALITY_PLAYER_ID));
            Assert.That(segment.ControlledSinceRound, Is.EqualTo(_CONTROLLED_SINCE_ROUND));
            Assert.That(segment.HealthyCount, Is.EqualTo(80));
            Assert.That(segment.SickCount, Is.EqualTo(20));
        }
    }

    [Test, Description("People arriving as a cohort the bank already holds join that segment, because the group is keyed on status, nationality and control round.")]
    public async Task ShouldMergeIntoAMatchingSegmentAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SetUpWithPeopleAsync([PeopleOf(_VILLAGE_ID, healthy: 80, injured: 20)], _VILLAGE_ID);

        await SetUpWithPeopleAsync([PeopleOf(_VILLAGE_ID, healthy: 5, injured: 1)], _VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PopulationSegment segment = await context.PopulationSegments.AsNoTracking().SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(segment.HealthyCount, Is.EqualTo(85));
            Assert.That(segment.SickCount, Is.EqualTo(21));
        }
    }

    [Test, Description("A builder with nobody left writes no segment, since an empty segment is deleted rather than kept.")]
    public async Task ShouldWriteNoSegmentForABuilderWithNobodyLeftAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await SetUpWithPeopleAsync([PeopleOf(_VILLAGE_ID, healthy: 0, injured: 0)], _VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.PopulationSegments.AnyAsync(), Is.False);
    }

    [Test, Description("A player's first village is recorded with the round it was completed in, which is what their golden age is worked out from.")]
    public async Task ShouldRecordTheFirstVillageWhenItCompletesAsync()
    {
        await SeedTurnAsync();
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await SetUpAsync(_VILLAGE_ID);

        Assert.That(await ReadFirstVillagesAsync(), Is.EqualTo(new[] { (_PLAYER_ID, _VILLAGE_ID, _COMPLETED_ON_ROUND) }));
    }

    [Test, Description("A camp is not a village, so completing one neither records a first village nor uses up the player's chance of one.")]
    public async Task ShouldNotCountACampAsTheFirstVillageAsync()
    {
        await SeedTurnAsync();
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);
        await SetUpAsync(_CAMP_ID);
        (int, int, int)[] afterTheCamp = await ReadFirstVillagesAsync();

        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SetUpAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(afterTheCamp, Is.Empty);
            Assert.That(await ReadFirstVillagesAsync(), Is.EqualTo(new[] { (_PLAYER_ID, _VILLAGE_ID, _COMPLETED_ON_ROUND) }));
        }
    }

    [TestCase(false, Description = "A second village is not the first, so it must not move the golden age to itself.")]
    [TestCase(true, Description = "Losing the first village does not make a later one the first, so a golden age can never restart.")]
    public async Task ShouldKeepTheFirstVillageWhenAnotherCompletesAsync(bool isFirstLost)
    {
        await SeedTurnAsync();
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SetUpAsync(_VILLAGE_ID);

        if (isFirstLost)
        {
            await RazeAsync(_VILLAGE_ID);
        }

        await SeedSettlementAsync(_SECOND_VILLAGE_ID, SettlementTier.Village, x: 4);
        await SetUpAsync(_SECOND_VILLAGE_ID);

        Assert.That(await ReadFirstVillagesAsync(), Is.EqualTo(new[] { (_PLAYER_ID, _VILLAGE_ID, _COMPLETED_ON_ROUND) }));
    }

    [TestCase(false, Description = "A village completed before milestones were recorded has none, but the next one is still not the player's first.")]
    [TestCase(true, Description = "A village completed before milestones were recorded still counts after it is lost.")]
    public async Task ShouldRecordNothingWhenAVillageWasCompletedBeforeMilestonesExistedAsync(bool isEarlierLost)
    {
        await SeedTurnAsync();
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        if (isEarlierLost)
        {
            await RazeAsync(_VILLAGE_ID);
        }

        await SeedSettlementAsync(_SECOND_VILLAGE_ID, SettlementTier.Village, x: 4);
        await SetUpAsync(_SECOND_VILLAGE_ID);

        Assert.That(await ReadFirstVillagesAsync(), Is.Empty);
    }

    [Test, Description("A village still being built is not completed, so it does not cost the player their golden age.")]
    public async Task ShouldRecordTheFirstVillageWhenAnotherIsUnderConstructionAsync()
    {
        await SeedTurnAsync();
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0, complete: false);
        await SeedSettlementAsync(_SECOND_VILLAGE_ID, SettlementTier.Village, x: 4);

        await SetUpAsync(_SECOND_VILLAGE_ID);

        Assert.That(await ReadFirstVillagesAsync(), Is.EqualTo(new[] { (_PLAYER_ID, _SECOND_VILLAGE_ID, _COMPLETED_ON_ROUND) }));
    }

    [Test, Description("Of two villages completed in one turn the one founded first is the first, so the choice does not depend on the order they are handed over in.")]
    public async Task ShouldChooseTheVillageFoundedFirstWhenTwoCompleteTogetherAsync()
    {
        await SeedTurnAsync();
        await SeedSettlementAsync(_SECOND_VILLAGE_ID, SettlementTier.Village, x: 4);
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await SetUpAsync(_SECOND_VILLAGE_ID, _VILLAGE_ID);

        Assert.That(await ReadFirstVillagesAsync(), Is.EqualTo(new[] { (_PLAYER_ID, _VILLAGE_ID, _COMPLETED_ON_ROUND) }));
    }

    [Test, Description("Another player's villages say nothing about this one's, so each player has a first village of their own.")]
    public async Task ShouldRecordTheFirstVillageWhenAnotherPlayerAlreadyHasOneAsync()
    {
        await SeedTurnAsync();
        await SeedSettlementAsync(_SECOND_VILLAGE_ID, SettlementTier.Village, x: 4, playerId: _NATIONALITY_PLAYER_ID);
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await SetUpAsync(_VILLAGE_ID);

        Assert.That(await ReadFirstVillagesAsync(), Is.EqualTo(new[] { (_PLAYER_ID, _VILLAGE_ID, _COMPLETED_ON_ROUND) }));
    }

    [Test, Description("The player is told of their golden age once, in the round the first village completed, and a later village brings no second announcement.")]
    public async Task ShouldAnnounceTheGoldenAgeOnceWhenTheFirstVillageCompletesAsync()
    {
        await SeedTurnAsync();
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SetUpAsync(_VILLAGE_ID);

        await SeedSettlementAsync(_SECOND_VILLAGE_ID, SettlementTier.Village, x: 4);
        await SetUpAsync(_SECOND_VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        List<PlayerNotification> notifications = await context.PlayerNotifications.AsNoTracking().ToListAsync();

        Assert.That(
            notifications.Select(row => (row.GameId, row.PlayerId, row.RoundNumber, row.NotificationType, row.SubjectType, row.SubjectId)),
            Is.EqualTo(new[]
            {
                (_GAME_ID, _PLAYER_ID, _COMPLETED_ON_ROUND, PlayerNotificationType.GoldenAgeBegun, (PlayerNotificationSubjectType?)PlayerNotificationSubjectType.Settlement, (int?)_VILLAGE_ID)
            }));
    }

    /// <summary>The Turn every seeded Settlement was completed on.</summary>
    private async Task SeedTurnAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerTurns.Add(new PlayerTurn { Id = _COMPLETED_ON_TURN_ID, TurnQueueId = 1, PlayerId = _PLAYER_ID, RoundNumber = _COMPLETED_ON_ROUND });

        await context.SaveChangesAsync();
    }

    private async Task RazeAsync(int structureInstanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        StructureInstance structure = await context.StructureInstances.SingleAsync(instance => instance.Id == structureInstanceId);
        context.Entry(structure).Property(instance => instance.RemovedOnTurnId).CurrentValue = 9;

        await context.SaveChangesAsync();
    }

    private async Task<(int PlayerId, int SettlementId, int Round)[]> ReadFirstVillagesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        List<PlayerMilestone> milestones = await context.PlayerMilestones
            .AsNoTracking()
            .Where(milestone => milestone.MilestoneType == PlayerMilestoneType.FirstVillageCompleted)
            .ToListAsync();

        return [.. milestones.Select(milestone => (milestone.PlayerId, milestone.SettlementId!.Value, milestone.ReachedOnRound))];
    }

    private Task SetUpAsync(params int[] structureInstanceIds)
    {
        return SetUpWithCargoAsync([], structureInstanceIds);
    }

    private Task SetUpWithCargoAsync(IReadOnlyCollection<BuilderCargo> cargo, params int[] structureInstanceIds)
    {
        return SetUpWithAsync(cargo, [], structureInstanceIds);
    }

    private Task SetUpWithPeopleAsync(IReadOnlyCollection<BuilderPeople> people, params int[] structureInstanceIds)
    {
        return SetUpWithAsync([], people, structureInstanceIds);
    }

    private async Task SetUpWithAsync(IReadOnlyCollection<BuilderCargo> cargo, IReadOnlyCollection<BuilderPeople> people, int[] structureInstanceIds)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _service.SetUpCompletedSettlementsAsync(context, _GAME_ID, _PLAYER_ID, structureInstanceIds, cargo, people);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
    }

    private static BuilderPeople PeopleOf(int structureInstanceId, int healthy, int injured)
    {
        return new BuilderPeople(structureInstanceId, _PEOPLE_ASSET_ID, _NATIONALITY_PLAYER_ID, _CONTROLLED_SINCE_ROUND, healthy, injured, HomeSettlementId: null);
    }

    private static BuilderCargo[] CargoOf(int structureInstanceId, long rawQuantity)
    {
        return [new BuilderCargo(structureInstanceId, _ASSET_ID, rawQuantity)];
    }

    private static long RawCampPool()
    {
        SettlementStorageRules.TryGetGenericPoolCapacity(SettlementTier.Camp, out long rawCapacity);

        return rawCapacity;
    }

    private async Task<long> ReadHeldAsync(int settlementId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.AssetBankBalances.Where(balance => balance.Bank.SettlementId == settlementId).SumAsync(balance => balance.Quantity);
    }

    private async Task AssertCampFeedsVillageAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Settlement camp = await context.Settlements.AsNoTracking().SingleAsync(settlement => settlement.Id == _CAMP_ID);
        Guid[] networkKeys = await context.AssetBanks.AsNoTracking().Select(bank => bank.NetworkKey).ToArrayAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(camp.ParentSettlementId, Is.EqualTo(_VILLAGE_ID));
            Assert.That(networkKeys, Has.Length.EqualTo(2));
            Assert.That(networkKeys.Distinct().Count(), Is.EqualTo(1), "The camp shares the village's network.");
        }
    }

    /// <summary>A settlement and the structure it stands on, which shares its id.</summary>
    private async Task SeedSettlementAsync(int settlementId, SettlementTier tier, int x, bool complete = true, int playerId = _PLAYER_ID)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.StructureInstances.Add(new StructureInstance
        {
            Id = settlementId,
            GameId = _GAME_ID,
            CampaignMapTileId = _MAP_OFFSET_ID + x,
            StructureId = 1,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = playerId,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = complete ? _COMPLETED_ON_TURN_ID : null
        });

        context.Settlements.Add(new Settlement
        {
            Id = settlementId,
            GameId = _GAME_ID,
            StructureInstanceId = settlementId,
            FoundingPlayerId = playerId,
            Name = tier == SettlementTier.Camp ? null : $"Settlement {settlementId}",
            Tier = tier,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        });

        await context.SaveChangesAsync();
    }
}
