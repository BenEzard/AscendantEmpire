using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.Domestic.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Domain.Enums.UnitDesigns;
using AscendantEmpire.Tests.Features.Maps.Shared;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="FeedSettlements"/>: what a Settlement's people eat at the end of the Round, where it comes from, and what going short costs them.
/// </summary>
/// <remarks>
/// In-memory: the process and the real consumption service read and write through LINQ and the change tracker only. The food catalogue is
/// <see cref="FoodDesignSeed"/>'s, every Asset priced at one per ration, and the human body is given one ration per person, so a holding's quantity is the
/// number of people it feeds.
/// </remarks>
[TestFixture]
internal class FeedSettlementsTests : InMemoryTestBase
{
    private const int _PLAYER_ID = 1;
    private const int _VILLAGE_ID = 11;
    private const int _SECOND_VILLAGE_ID = 12;
    private const int _ROUND_NUMBER = 4;
    private const int _CIVILIANS_ASSET_ID = 900;
    private const int _SLAVES_ASSET_ID = 901;
    private const int _PRISONERS_ASSET_ID = 902;
    private const int _WOOD_ASSET_ID = 903;
    private const int _OTHER_PLAYER_ID = 2;
    private const int _PREVIOUS_ROUND_TURN_ID = 2;
    private const int _CURRENT_ROUND_TURN_ID = 3;

    /// <summary>Enough for a thousand people to grow by whatever the growth cap allows.</summary>
    private const long _AMPLE_HARVEST = 1_000 + (SettlementGrowthCalculator.FOOD_PER_NEW_PERSON * 1_000);

    private FeedSettlements _process = null!;
    private int _gameId;
    private int _berriesAssetId;
    private int _nextStructureId = 100;

    [SetUp]
    public async Task SetUpProcessAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        FoodDesignSeed.FoodDesign design = await FoodDesignSeed.SeedAsync(context);
        _berriesAssetId = design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE];

        var human = new UnitComponent { Code = UnitComponentSeedData.HUMAN_BODY_CODE, DisplayName = "Human", ComponentType = ComponentType.Body };
        context.UnitComponents.Add(human);

        var game = new GameIndex
        {
            CampaignMapIndexId = 1,
            GameName = "Settlement Meal Tests",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 123456789,
            BattleMapSize = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE,
            MapWidth = 10,
            MapHeight = 10,
            CampaignMapOffsetId = 0
        };

        context.GameIndex.Add(game);

        context.PlayerTurns.AddRange(
            new PlayerTurn { Id = _PREVIOUS_ROUND_TURN_ID, TurnQueueId = 1, PlayerId = _PLAYER_ID, RoundNumber = _ROUND_NUMBER - 1 },
            new PlayerTurn { Id = _CURRENT_ROUND_TURN_ID, TurnQueueId = 1, PlayerId = _PLAYER_ID, RoundNumber = _ROUND_NUMBER });

        // The prisoners are found by their code, which is how growth tells them apart. The wood is outside the Food set, so it feeds nobody.
        int storageClassId = await context.StorageClasses.Select(storageClass => storageClass.Id).SingleAsync();
        int metaCategoryId = await context.AssetMetaCategories.Select(category => category.Id).SingleAsync();

        context.Assets.AddRange(
            new Asset
            {
                Id = _CIVILIANS_ASSET_ID,
                Code = PopulationAssetCodes.CIVILIANS,
                DisplayName = "Civilians",
                IconPath = "/icon.png",
                IsGradedAsset = false,
                SortOrder = 99,
                AssetMetaCategoryId = metaCategoryId,
                StorageClassId = storageClassId
            },
            new Asset
            {
                Id = _PRISONERS_ASSET_ID,
                Code = PopulationAssetCodes.PRISONERS_OF_WAR,
                DisplayName = "Prisoners of War",
                IconPath = "/icon.png",
                IsGradedAsset = false,
                SortOrder = 100,
                AssetMetaCategoryId = metaCategoryId,
                StorageClassId = storageClassId
            },
            new Asset
            {
                Id = _WOOD_ASSET_ID,
                Code = "Materials.Wood",
                DisplayName = "Wood",
                IconPath = "/icon.png",
                IsGradedAsset = false,
                SortOrder = 101,
                AssetMetaCategoryId = metaCategoryId,
                StorageClassId = storageClassId
            });

        await context.SaveChangesAsync();

        context.UnitComponentSupplyRequirements.Add(new UnitComponentSupplyRequirement { UnitComponentId = human.Id, SupplySetId = design.SupplySetId, Quantity = 1_000 });

        await context.SaveChangesAsync();

        _gameId = game.Id;

        _process = new FeedSettlements(
            new SupplySetMembershipReader(),
            new PlayerRationReader(),
            new CarriedFoodConsumptionService(new AssetRoundRecorder(), NullLogger<CarriedFoodConsumptionService>.Instance),
            NullLogger<FeedSettlements>.Instance);
    }

    [Test, Description("Everyone eats, the sick included, so the meal is the whole headcount and nobody is harmed while the bank covers it.")]
    public async Task ShouldFeedEveryoneOutOfTheOwnBankAsync()
    {
        int bankId = await AddVillageAsync(_VILLAGE_ID, berries: 100, Civilians(healthy: 30, sick: 10));

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await HeldAsync(bankId), Is.EqualTo(60));
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (31, 9) }), "Nobody is lost, and one of the sick recovers.");
        }
    }

    [Test, Description("Each group of a fed Settlement recovers its own share of its sick, rounded up so a small group is never stuck sick.")]
    public async Task ShouldHealTheSickOfEachGroupWhenFedInFullAsync()
    {
        PopulationSegment slaves = Slaves(healthy: 10);
        slaves.SickCount = 1;
        await AddVillageAsync(_VILLAGE_ID, berries: 200, Civilians(healthy: 50, sick: 100), slaves);

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EquivalentTo(new[] { (55, 95), (11, 0) }));
    }

    [Test, Description("A Settlement short of its meal by any amount heals nobody, even where the shortfall is too small to cost anyone.")]
    public async Task ShouldNotHealTheSickWhenTheSettlementWentShortAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 999, Civilians(healthy: 900, sick: 100));

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (900, 100) }));
    }

    [Test, Description("The network covers what the own bank cannot, so a Settlement starves only when neither has the food.")]
    public async Task ShouldDrawTheRestFromTheNetworkAsync()
    {
        Guid network = Guid.NewGuid();
        int ownBankId = await AddVillageAsync(_VILLAGE_ID, berries: 10, networkKey: network, people: [Civilians(healthy: 40)]);
        int siblingBankId = await AddVillageAsync(_SECOND_VILLAGE_ID, berries: 50, networkKey: network);

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await HeldAsync(ownBankId), Is.Zero);
            Assert.That(await HeldAsync(siblingBankId), Is.EqualTo(20));
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (40, 0) }));
        }
    }

    [Test, Description("The meal is spending out of a Settlement's store, so it is recorded as the holder's usage for the Round.")]
    public async Task ShouldRecordTheMealAsUsageAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 100, Civilians(healthy: 40));

        await FeedAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        PlayerAssetUsage usage = await context.PlayerAssetUsages.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(usage.PlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(usage.RoundNumber, Is.EqualTo(_ROUND_NUMBER));
            Assert.That(usage.AssetId, Is.EqualTo(_berriesAssetId));
            Assert.That(usage.UsedQuantity, Is.EqualTo(ScaledAmount.FromWhole(40).RawValue));
        }
    }

    [Test, Description("An unfed meal costs a share of the people on the underfed Force's footing: the healthy fall sick first, and some of the casualties die.")]
    public async Task ShouldMakeTheUnfedSickAndKillSomeAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 0, Civilians(healthy: 100));

        await FeedAsync();

        (int healthy, int sick) = (await ReadPeopleAsync(_VILLAGE_ID)).Single();

        using (Assert.EnterMultipleScope())
        {
            // A whole round unfed costs 34% of the people, of whom between 10% and 30% die.
            Assert.That(healthy, Is.EqualTo(66));
            Assert.That(sick, Is.InRange(34 - 10, 34 - 3));
        }
    }

    [Test, Description("A Settlement's losses are spread across its groups by headcount, so a larger group loses more people than a smaller one.")]
    public async Task ShouldSpreadTheLossesAcrossGroupsByHeadcountAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 0, Civilians(healthy: 100), Slaves(healthy: 50));

        await FeedAsync();

        Dictionary<int, int> healthyByAssetId = await ReadHealthyByAssetIdAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(healthyByAssetId[_CIVILIANS_ASSET_ID], Is.EqualTo(66));
            Assert.That(healthyByAssetId[_SLAVES_ASSET_ID], Is.EqualTo(33));
        }
    }

    [Test, Description("A group starvation leaves with nobody is deleted, as an emptied group always is.")]
    public async Task ShouldDeleteAGroupLeftWithNobodyAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 0, Civilians(healthy: 0, sick: 1));

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.Empty);
    }

    [Test, Description("A razed Settlement has no people to feed, so its bank is left alone.")]
    public async Task ShouldNotFeedARazedSettlementAsync()
    {
        int bankId = await AddVillageAsync(_VILLAGE_ID, berries: 100, removedOnTurnId: 9, people: [Civilians(healthy: 40)]);

        await FeedAsync();

        Assert.That(await HeldAsync(bankId), Is.EqualTo(100));
    }

    [Test, Description("The builders already ate as a Force this Round, so a Settlement completed in it with an empty bank starves nobody.")]
    public async Task ShouldNotStarveASettlementWhenItCompletedThisRoundAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 0, completedOnTurnId: _CURRENT_ROUND_TURN_ID, people: [Civilians(healthy: 100)]);

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100, 0) }));
    }

    [Test, Description("Growth is the second phase of a meal that a Settlement completed this Round does not have, so its bank is untouched and nobody is born.")]
    public async Task ShouldNotFeedOrGrowASettlementWhenItCompletedThisRoundAsync()
    {
        int bankId = await AddVillageAsync(_VILLAGE_ID, berries: 1_000, completedOnTurnId: _CURRENT_ROUND_TURN_ID, people: [Civilians(healthy: 100)]);
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 100 + SettlementGrowthCalculator.FOOD_PER_NEW_PERSON);

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await HeldAsync(bankId), Is.EqualTo(1_000));
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100, 0) }));
        }
    }

    [Test, Description("Only the completion Round's meal is skipped, so a Settlement completed the Round before eats and grows as normal.")]
    public async Task ShouldFeedAndGrowASettlementWhenItCompletedThePreviousRoundAsync()
    {
        int bankId = await AddVillageAsync(_VILLAGE_ID, berries: 1_000, completedOnTurnId: _PREVIOUS_ROUND_TURN_ID, people: [Civilians(healthy: 100)]);
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 100 + SettlementGrowthCalculator.FOOD_PER_NEW_PERSON);

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await HeldAsync(bankId), Is.EqualTo(900));
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (101, 0) }));
        }
    }

    [Test, Description("A new Settlement skips only its own meal, so its bank still feeds an older Settlement on the same network.")]
    public async Task ShouldStillFeedTheNetworkWhenOneOfItsSettlementsCompletedThisRoundAsync()
    {
        Guid network = Guid.NewGuid();
        await AddVillageAsync(_VILLAGE_ID, berries: 0, networkKey: network, people: [Civilians(healthy: 40)]);
        int newBankId = await AddVillageAsync(_SECOND_VILLAGE_ID, berries: 50, networkKey: network, completedOnTurnId: _CURRENT_ROUND_TURN_ID, people: [Civilians(healthy: 30)]);

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await HeldAsync(newBankId), Is.EqualTo(10));
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (40, 0) }));
            Assert.That(await ReadPeopleAsync(_SECOND_VILLAGE_ID), Is.EqualTo(new[] { (30, 0) }));
        }
    }

    [Test, Description("A Settlement fed in full grows by what its own harvest left over this Round, and growth spends none of the bank.")]
    public async Task ShouldGrowCiviliansOnTheRoundsSurplusAsync()
    {
        int bankId = await AddVillageAsync(_VILLAGE_ID, berries: 1_000, Civilians(healthy: 100));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 100 + SettlementGrowthCalculator.FOOD_PER_NEW_PERSON);

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (101, 0) }));
            Assert.That(await HeldAsync(bankId), Is.EqualTo(900));
        }
    }

    [Test, Description("A Settlement that went short of its meal by any amount does not grow that Round, so it never starves and grows in the same step.")]
    public async Task ShouldNotGrowASettlementThatWentShortAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 999, Civilians(healthy: 1_000));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 1_000 + (SettlementGrowthCalculator.FOOD_PER_NEW_PERSON * 50));

        await FeedAsync();

        // A thousandth short is below starvation's threshold, so nobody is harmed either: the headcount stands exactly.
        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (1_000, 0) }));
    }

    [Test, Description("Food lost for want of storage still counts as produced, since the surplus is a signal of what the land gave, not of what was kept.")]
    public async Task ShouldCountFoodLostForWantOfStorageAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 100, Civilians(healthy: 100));
        long produced = 100 + SettlementGrowthCalculator.FOOD_PER_NEW_PERSON;
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced, lost: produced);

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (101, 0) }));
    }

    [Test, Description("Only what the people eat counts towards the surplus, so a harvest of materials outside the Food set grows nobody.")]
    public async Task ShouldIgnoreProductionOutsideTheFoodSetAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 100, Civilians(healthy: 100));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 100);
        await AddProductionAsync(_VILLAGE_ID, _WOOD_ASSET_ID, produced: SettlementGrowthCalculator.FOOD_PER_NEW_PERSON * 10);

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100, 0) }));
    }

    [Test, Description("The surplus is this Round's flow, so an earlier Round's harvest grows nobody now.")]
    public async Task ShouldCountOnlyThisRoundsProductionAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 100, Civilians(healthy: 100));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: SettlementGrowthCalculator.FOOD_PER_NEW_PERSON * 50, roundNumber: _ROUND_NUMBER - 1);

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100, 0) }));
    }

    [Test, Description("The harvest is the Settlement's whoever recorded it, so production under the owner it had before a conquest this Round still counts.")]
    public async Task ShouldCountProductionRecordedUnderAPreviousOwnerAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 1_000, Civilians(healthy: 100));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 100 + SettlementGrowthCalculator.FOOD_PER_NEW_PERSON, playerId: _OTHER_PLAYER_ID);

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (101, 0) }));
    }

    [Test, Description("Prisoners of war never grow, so a Settlement holding only prisoners adds nobody however much it harvested.")]
    public async Task ShouldNeverGrowPrisonersOfWarAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 50, Prisoners(healthy: 50));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 50 + (SettlementGrowthCalculator.FOOD_PER_NEW_PERSON * 50));

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (50, 0) }));
    }

    [Test, Description("New people are shared across the groups that can grow by healthy headcount, and the prisoners neither count towards the cap nor gain any.")]
    public async Task ShouldShareTheNewPeopleAcrossEligibleGroupsAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 1_500, Civilians(healthy: 600), Slaves(healthy: 400), Prisoners(healthy: 500));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 1_500 + (SettlementGrowthCalculator.FOOD_PER_NEW_PERSON * 1_000));

        await FeedAsync();

        // A thousand eligible people grow by the rate's whole per-thousand figure.
        int[] expected = SettlementGrowthCalculator.DistributeNewPopulationToGroups(SettlementGrowthCalculator.MAX_GROWTH_RATE_PER_THOUSAND, [600, 400]);
        List<PopulationSegment> groups = await ReadGroupsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(groups.Single(group => group.AssetId == _CIVILIANS_ASSET_ID).HealthyCount, Is.EqualTo(600 + expected[0]));
            Assert.That(groups.Single(group => group.AssetId == _SLAVES_ASSET_ID && group.ControlledSinceRound == 1).HealthyCount, Is.EqualTo(400));
            Assert.That(groups.Single(group => group.AssetId == _SLAVES_ASSET_ID && group.ControlledSinceRound == _ROUND_NUMBER).HealthyCount, Is.EqualTo(expected[1]));
            Assert.That(groups.Single(group => group.AssetId == _PRISONERS_ASSET_ID).HealthyCount, Is.EqualTo(500));
        }
    }

    [Test, Description("A subjugated group's children are a new row of the same status and nationality controlled from this Round, so they serve the full term.")]
    public async Task ShouldPutSubjugatedChildrenInANewRowForThisRoundAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 100, Slaves(healthy: 100));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 100 + SettlementGrowthCalculator.FOOD_PER_NEW_PERSON);

        await FeedAsync();

        List<PopulationSegment> groups = await ReadGroupsAsync(_VILLAGE_ID);
        PopulationSegment children = groups.Single(group => group.ControlledSinceRound == _ROUND_NUMBER);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(groups.Single(group => group.ControlledSinceRound == 1).HealthyCount, Is.EqualTo(100));
            Assert.That(children.AssetId, Is.EqualTo(_SLAVES_ASSET_ID));
            Assert.That(children.NationalityPlayerId, Is.EqualTo(_OTHER_PLAYER_ID));
            Assert.That((children.HealthyCount, children.SickCount), Is.EqualTo((1, 0)));
        }
    }

    [Test, Description("Children join a row of the same status and nationality captured this Round rather than duplicating it, as the segment's unique key requires.")]
    public async Task ShouldAddToARowCapturedThisRoundAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 150, Slaves(healthy: 100), Slaves(healthy: 50, controlledSinceRound: _ROUND_NUMBER));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 150 + SettlementGrowthCalculator.FOOD_PER_NEW_PERSON);

        await FeedAsync();

        List<PopulationSegment> groups = await ReadGroupsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(groups, Has.Count.EqualTo(2));
            Assert.That(groups.Single(group => group.ControlledSinceRound == 1).HealthyCount, Is.EqualTo(100));
            Assert.That(groups.Single(group => group.ControlledSinceRound == _ROUND_NUMBER).HealthyCount, Is.EqualTo(51));
        }
    }

    [Test, Description("Only the healthy count towards growth, so a Settlement of the sick adds nobody however much it harvested.")]
    public async Task ShouldNotGrowOnTheSickAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 50, Civilians(healthy: 0, sick: 50));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 50 + (SettlementGrowthCalculator.FOOD_PER_NEW_PERSON * 50));

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (3, 47) }), "Some recover, but nobody is born.");
    }

    [Test, Description("A group on a short ration eats that share of its meal, and being fed its ration in full it goes short of nothing.")]
    public async Task ShouldDrawTheRationedMealWhenTheGroupIsOnAShortRationAsync()
    {
        int bankId = await AddVillageAsync(_VILLAGE_ID, berries: 100, Civilians(healthy: 40));
        await SetRationAsync(_CIVILIANS_ASSET_ID, _PLAYER_ID, Ration.Half);

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await HeldAsync(bankId), Is.EqualTo(100 - RationEffects.ScaleMeal(ScaledAmount.FromWhole(40), Ration.Half).ToWholeRoundedDown()));
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (40, 0) }));
        }
    }

    [Test, Description("The surplus is measured against at least a full meal, so a short ration saves food in the bank but never buys children.")]
    public async Task ShouldNotGrowFasterWhenTheSettlementIsOnAShortRationAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 1_000, Civilians(healthy: 100));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 100 + SettlementGrowthCalculator.FOOD_PER_NEW_PERSON);
        await SetRationAsync(_CIVILIANS_ASSET_ID, _PLAYER_ID, Ration.Half);

        await FeedAsync();

        // A full meal leaves one child's worth, which the half ration's fertility then cuts.
        int children = SettlementGrowthCalculator.ApplyFertility([1], [Ration.Half])[0];

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100 + children, 0) }));
    }

    [Test, Description("A generous meal is food the harvest no longer leaves over, so it comes out of the surplus that pays for children.")]
    public async Task ShouldChargeTheGenerousMealAgainstTheSurplusAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 1_000, Civilians(healthy: 100));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 100 + SettlementGrowthCalculator.FOOD_PER_NEW_PERSON);
        await SetRationAsync(_CIVILIANS_ASSET_ID, _PLAYER_ID, Ration.Generous);

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100, 0) }));
    }

    [Test, Description("A Settlement whose every group is starved of children by its ration grows nobody, however large its surplus.")]
    public async Task ShouldGrowNobodyWhenEveryGroupIsOnAQuarterRationAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 1_000, Civilians(healthy: 100), Slaves(healthy: 100));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 200 + (SettlementGrowthCalculator.FOOD_PER_NEW_PERSON * 100));
        await SetRationAsync(_CIVILIANS_ASSET_ID, _PLAYER_ID, Ration.Quarter);
        await SetRationAsync(_SLAVES_ASSET_ID, _OTHER_PLAYER_ID, Ration.Quarter);

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(RationEffects.FertilityPerThousand(Ration.Quarter), Is.Zero, "The fixture needs a quarter ration to bear no children.");
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100, 0), (100, 0) }));
        }
    }

    [Test, Description("Fertility is per group, so slaves on a short ration lose their children while the well-fed civilians keep theirs.")]
    public async Task ShouldStillGrowTheWellFedGroupWhenTheSlavesAreOnAShortRationAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 1_000, Civilians(healthy: 600), Slaves(healthy: 400));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 1_000 + (SettlementGrowthCalculator.FOOD_PER_NEW_PERSON * 1_000));
        await SetRationAsync(_SLAVES_ASSET_ID, _OTHER_PLAYER_ID, Ration.Quarter);

        await FeedAsync();

        int[] shares = SettlementGrowthCalculator.DistributeNewPopulationToGroups(SettlementGrowthCalculator.MAX_GROWTH_RATE_PER_THOUSAND, [600, 400]);
        int[] born = SettlementGrowthCalculator.ApplyFertility(shares, [Ration.Full, Ration.Quarter]);
        List<PopulationSegment> groups = await ReadGroupsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(groups.Single(group => group.AssetId == _CIVILIANS_ASSET_ID).HealthyCount, Is.EqualTo(600 + born[0]));
            Assert.That(groups.Where(group => group.AssetId == _SLAVES_ASSET_ID && group.ControlledSinceRound == _ROUND_NUMBER).Sum(group => group.HealthyCount), Is.EqualTo(born[1]));
            Assert.That(born[1], Is.LessThan(shares[1]), "The fixture needs the short ration to cost the slaves children.");
        }
    }

    [Test, Description("The higher growth cap belongs to the player, so it covers every settlement they hold and none of anybody else's.")]
    public async Task ShouldRaiseTheGrowthCapInEverySettlementOfThatPlayerOnlyAsync()
    {
        const int RIVAL_VILLAGE_ID = 13;

        await AddFirstVillageAsync(_VILLAGE_ID);
        await AddVillageAsync(_SECOND_VILLAGE_ID, berries: 1_000, Civilians(healthy: 1_000));
        await AddVillageAsync(RIVAL_VILLAGE_ID, berries: 1_000, playerId: _OTHER_PLAYER_ID, people: [Civilians(healthy: 1_000)]);
        await AddProductionAsync(_SECOND_VILLAGE_ID, _berriesAssetId, produced: _AMPLE_HARVEST);
        await AddProductionAsync(RIVAL_VILLAGE_ID, _berriesAssetId, produced: _AMPLE_HARVEST, playerId: _OTHER_PLAYER_ID);

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadPeopleAsync(_SECOND_VILLAGE_ID), Is.EqualTo(new[] { (1_000 + GoldenAge.GROWTH_RATE_PER_THOUSAND, 0) }));
            Assert.That(await ReadPeopleAsync(RIVAL_VILLAGE_ID), Is.EqualTo(new[] { (1_000 + SettlementGrowthCalculator.MAX_GROWTH_RATE_PER_THOUSAND, 0) }));
        }
    }

    [Test, Description("Newcomers join once births and healing are worked out, so they bring no children in the round they arrive.")]
    public async Task ShouldAddTheNewcomersAfterTheBirthsAsync()
    {
        // The newcomers would lift this headcount over the next whole child.
        const int HEALTHY = 1_000 - GoldenAge.NEWCOMERS_PER_ROUND;

        await AddFirstVillageAsync(_VILLAGE_ID, Civilians(healthy: HEALTHY));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: _AMPLE_HARVEST);

        await FeedAsync();

        const int BIRTHS = HEALTHY * GoldenAge.GROWTH_RATE_PER_THOUSAND / 1_000;

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (HEALTHY + BIRTHS + GoldenAge.NEWCOMERS_PER_ROUND, 0) }));
    }

    [Test, Description("The joining belongs to the first village, so the player's other settlements gain nobody from outside.")]
    public async Task ShouldAddNewcomersToTheFirstVillageOnlyAsync()
    {
        await AddFirstVillageAsync(_VILLAGE_ID, Civilians(healthy: 100));
        await AddVillageAsync(_SECOND_VILLAGE_ID, berries: 100, Civilians(healthy: 100));

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100 + GoldenAge.NEWCOMERS_PER_ROUND, 0) }));
            Assert.That(await ReadPeopleAsync(_SECOND_VILLAGE_ID), Is.EqualTo(new[] { (100, 0) }));
        }
    }

    [Test, Description("Nobody joins a village that went short by any amount, even too little to cost anyone, which is the test healing uses.")]
    public async Task ShouldAddNobodyWhenTheFirstVillageWentShortAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 999, Civilians(healthy: 1_000));
        await CompleteFirstVillageAsync(_VILLAGE_ID);

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (1_000, 0) }));
    }

    [Test, Description("The first village has no meal in the round it is completed, so nobody joins until the round after.")]
    public async Task ShouldAddNobodyInTheRoundTheFirstVillageCompletesAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 1_000, completedOnTurnId: _CURRENT_ROUND_TURN_ID, people: [Civilians(healthy: 100)]);
        await CompleteFirstVillageAsync(_VILLAGE_ID, onRound: _ROUND_NUMBER);

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100, 0) }));
    }

    [Test, Description("Once its rounds are up the golden age leaves nothing behind: the ordinary growth cap is back and nobody joins.")]
    public async Task ShouldGrowAsNormalWhenTheGoldenAgeIsOverAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 1_000, Civilians(healthy: 1_000));
        await CompleteFirstVillageAsync(_VILLAGE_ID, onRound: _ROUND_NUMBER - GoldenAge.LENGTH_IN_ROUNDS - 1);
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: _AMPLE_HARVEST);

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (1_000 + SettlementGrowthCalculator.MAX_GROWTH_RATE_PER_THOUSAND, 0) }));
    }

    [Test, Description("Losing the first village ends the joining, but the higher growth cap is the player's and runs its course.")]
    public async Task ShouldKeepTheHigherGrowthCapButAddNobodyWhenTheFirstVillageIsLostAsync()
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 1_000, removedOnTurnId: 9, people: [Civilians(healthy: 100)]);
        await CompleteFirstVillageAsync(_VILLAGE_ID);
        await AddVillageAsync(_SECOND_VILLAGE_ID, berries: 1_000, Civilians(healthy: 1_000));
        await AddProductionAsync(_SECOND_VILLAGE_ID, _berriesAssetId, produced: _AMPLE_HARVEST);

        await FeedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100, 0) }));
            Assert.That(await ReadPeopleAsync(_SECOND_VILLAGE_ID), Is.EqualTo(new[] { (1_000 + GoldenAge.GROWTH_RATE_PER_THOUSAND, 0) }));
        }
    }

    [TestCase(false, Description = "People join their own tribe's village, so a captor gains nobody by holding it.")]
    [TestCase(true, Description = "A captor's own golden age is tied to their own first village, not to one they captured.")]
    public async Task ShouldAddNobodyWhenTheFirstVillageIsHeldByAnotherPlayerAsync(bool hasCaptorAGoldenAge)
    {
        await AddVillageAsync(_VILLAGE_ID, berries: 100, playerId: _OTHER_PLAYER_ID, people: [Civilians(healthy: 100)]);
        await CompleteFirstVillageAsync(_VILLAGE_ID);

        if (hasCaptorAGoldenAge)
        {
            await CompleteFirstVillageAsync(_SECOND_VILLAGE_ID, playerId: _OTHER_PLAYER_ID);
        }

        await FeedAsync();

        Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (100, 0) }));
    }

    [Test, Description("Newcomers are the player's own civilians, so a village of slaves gains a group of civilians rather than more slaves.")]
    public async Task ShouldAddNewcomersAsOwnCiviliansWhenTheVillageHasNoneAsync()
    {
        await AddFirstVillageAsync(_VILLAGE_ID, Slaves(healthy: 100));

        await FeedAsync();

        List<PopulationSegment> groups = await ReadGroupsAsync(_VILLAGE_ID);
        PopulationSegment civilians = groups.Single(group => group.AssetId == _CIVILIANS_ASSET_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(groups.Single(group => group.AssetId == _SLAVES_ASSET_ID).HealthyCount, Is.EqualTo(100));
            Assert.That(civilians.HealthyCount, Is.EqualTo(GoldenAge.NEWCOMERS_PER_ROUND));
            Assert.That(civilians.NationalityPlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(civilians.ControlledSinceRound, Is.Null, "Nobody holds civilians under control.");
        }
    }

    [Test, Description("Births and arrivals are recorded apart, which is what lets the player see where new people came from.")]
    public async Task ShouldRecordBirthsAndArrivalsApartAsync()
    {
        await AddFirstVillageAsync(_VILLAGE_ID, Civilians(healthy: 100));
        await AddProductionAsync(_VILLAGE_ID, _berriesAssetId, produced: 100 + (SettlementGrowthCalculator.FOOD_PER_NEW_PERSON * 2));
        await AddVillageAsync(_SECOND_VILLAGE_ID, berries: 0, Civilians(healthy: 100));

        await FeedAsync();

        Assert.That(
            await ReadPopulationChangesAsync(),
            Is.EqualTo(new[] { (_VILLAGE_ID, _ROUND_NUMBER, 2, GoldenAge.NEWCOMERS_PER_ROUND), (_SECOND_VILLAGE_ID, _ROUND_NUMBER, 0, 0) }));
    }

    [Test, Description("A round's processing can be run again after a later step fails, so a round already recorded is added to rather than breaking the key.")]
    public async Task ShouldAddToTheRecordWhenTheRoundIsProcessedAgainAsync()
    {
        await AddFirstVillageAsync(_VILLAGE_ID, Civilians(healthy: 100));

        await FeedAsync();
        await FeedAsync();

        Assert.That(await ReadPopulationChangesAsync(), Is.EqualTo(new[] { (_VILLAGE_ID, _ROUND_NUMBER, 0, GoldenAge.NEWCOMERS_PER_ROUND * 2) }));
    }

    private async Task<(int SettlementId, int Round, int Births, int Arrivals)[]> ReadPopulationChangesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        List<SettlementPopulationChange> changes = await context.SettlementPopulationChanges.AsNoTracking().OrderBy(change => change.SettlementId).ToListAsync();

        return [.. changes.Select(change => (change.SettlementId, change.RoundNumber, change.Births, change.Arrivals))];
    }

    /// <summary>
    /// Writes a well-stocked village completed last Round as the Player's first.
    /// </summary>
    private async Task AddFirstVillageAsync(int settlementId, params PopulationSegment[] people)
    {
        await AddVillageAsync(settlementId, berries: 10_000, people);
        await CompleteFirstVillageAsync(settlementId);
    }

    private async Task CompleteFirstVillageAsync(int settlementId, int onRound = _ROUND_NUMBER - 1, int playerId = _PLAYER_ID)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerMilestones.Add(new PlayerMilestone
        {
            PlayerId = playerId,
            MilestoneType = PlayerMilestoneType.FirstVillageCompleted,
            ReachedOnRound = onRound,
            SettlementId = settlementId
        });

        await context.SaveChangesAsync();
    }

    private async Task SetRationAsync(int assetId, int nationalityPlayerId, Ration ration)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerPopulationRations.Add(new PlayerPopulationRation { PlayerId = _PLAYER_ID, AssetId = assetId, NationalityPlayerId = nationalityPlayerId, Ration = ration });

        await context.SaveChangesAsync();
    }

    private static PopulationSegment Civilians(int healthy, int sick = 0)
    {
        return new PopulationSegment { AssetId = _CIVILIANS_ASSET_ID, NationalityPlayerId = _PLAYER_ID, HealthyCount = healthy, SickCount = sick };
    }

    private static PopulationSegment Slaves(int healthy, int controlledSinceRound = 1)
    {
        return new PopulationSegment { AssetId = _SLAVES_ASSET_ID, NationalityPlayerId = _OTHER_PLAYER_ID, ControlledSinceRound = controlledSinceRound, HealthyCount = healthy };
    }

    private static PopulationSegment Prisoners(int healthy)
    {
        return new PopulationSegment { AssetId = _PRISONERS_ASSET_ID, NationalityPlayerId = _OTHER_PLAYER_ID, ControlledSinceRound = 1, HealthyCount = healthy };
    }

    /// <summary>
    /// Records what a Settlement produced in a Round, in whole units, as the harvest would.
    /// </summary>
    private async Task AddProductionAsync(int settlementId, int assetId, long produced, long lost = 0, int playerId = _PLAYER_ID, int roundNumber = _ROUND_NUMBER)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerAssetProductions.Add(new PlayerAssetProduction
        {
            PlayerId = playerId,
            RoundNumber = roundNumber,
            AssetId = assetId,
            SettlementId = settlementId,
            ProducedQuantity = ScaledAmount.FromWhole(produced).RawValue,
            LostQuantity = ScaledAmount.FromWhole(lost).RawValue
        });

        await context.SaveChangesAsync();
    }

    private async Task<List<PopulationSegment>> ReadGroupsAsync(int settlementId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PopulationSegments
            .AsNoTracking()
            .Where(segment => segment.AssetBank.SettlementId == settlementId)
            .OrderBy(segment => segment.Id)
            .ToListAsync();
    }

    private Task<int> AddVillageAsync(int settlementId, long berries, params PopulationSegment[] people)
    {
        return AddVillageAsync(settlementId, berries, networkKey: null, people: people);
    }

    /// <summary>
    /// Writes a finished village with its Structure and bank, holding the given berries and people, and returns the bank's id.
    /// </summary>
    private async Task<int> AddVillageAsync(
        int settlementId,
        long berries,
        Guid? networkKey = null,
        int? removedOnTurnId = null,
        int completedOnTurnId = _PREVIOUS_ROUND_TURN_ID,
        int playerId = _PLAYER_ID,
        params PopulationSegment[] people)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int structureId = _nextStructureId++;

        context.StructureInstances.Add(new StructureInstance
        {
            Id = structureId,
            GameId = _gameId,
            CampaignMapTileId = structureId,
            StructureId = 1,
            SlotType = TileSlotType.Primary,
            OwnedByPlayerId = playerId,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = completedOnTurnId,
            RemovedOnTurnId = removedOnTurnId
        });

        context.Settlements.Add(new Settlement
        {
            Id = settlementId,
            GameId = _gameId,
            StructureInstanceId = structureId,
            FoundingPlayerId = _PLAYER_ID,
            Tier = SettlementTier.Village,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        });

        var bank = new AssetBank
        {
            PlayerId = playerId,
            Kind = AssetBankKind.Settlement,
            SettlementId = settlementId,
            NetworkKey = networkKey ?? Guid.NewGuid(),
            PopulationSegments = [.. people]
        };

        if (berries > 0)
        {
            bank.Balances.Add(new AssetBankBalance { AssetId = _berriesAssetId, Quantity = ScaledAmount.FromWhole(berries).RawValue });
        }

        context.AssetBanks.Add(bank);

        await context.SaveChangesAsync();

        return bank.Id;
    }

    private async Task FeedAsync()
    {
        string error = await _process.ProcessAsync(new TurnPipelineContextData(TurnPipelineType.EndCampaignRound, _gameId, _ROUND_NUMBER) { SharedDbContext = OpenCallersContext() });

        Assert.That(error, Is.Empty);
    }

    private async Task<long> HeldAsync(int bankId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        long raw = await context.AssetBankBalances.Where(balance => balance.AssetBankId == bankId).SumAsync(balance => balance.Quantity);

        return ScaledAmount.FromRaw(raw).ToWholeRoundedDown();
    }

    private async Task<(int Healthy, int Sick)[]> ReadPeopleAsync(int settlementId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var people = await context.PopulationSegments
            .Where(segment => segment.AssetBank.SettlementId == settlementId)
            .OrderBy(segment => segment.Id)
            .Select(segment => new { segment.HealthyCount, segment.SickCount })
            .ToListAsync();

        return [.. people.Select(group => (group.HealthyCount, group.SickCount))];
    }

    private async Task<Dictionary<int, int>> ReadHealthyByAssetIdAsync(int settlementId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PopulationSegments
            .Where(segment => segment.AssetBank.SettlementId == settlementId)
            .ToDictionaryAsync(segment => segment.AssetId, segment => segment.HealthyCount);
    }
}
