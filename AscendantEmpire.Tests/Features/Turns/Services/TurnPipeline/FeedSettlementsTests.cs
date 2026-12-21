using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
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

        await context.SaveChangesAsync();

        context.UnitComponentSupplyRequirements.Add(new UnitComponentSupplyRequirement { UnitComponentId = human.Id, SupplySetId = design.SupplySetId, Quantity = 1_000 });

        await context.SaveChangesAsync();

        _gameId = game.Id;

        _process = new FeedSettlements(
            DbFactory,
            new SupplySetMembershipReader(),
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
            Assert.That(await ReadPeopleAsync(_VILLAGE_ID), Is.EqualTo(new[] { (30, 10) }));
        }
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

    private static PopulationSegment Civilians(int healthy, int sick = 0)
    {
        return new PopulationSegment { AssetId = _CIVILIANS_ASSET_ID, NationalityPlayerId = _PLAYER_ID, HealthyCount = healthy, SickCount = sick };
    }

    private static PopulationSegment Slaves(int healthy)
    {
        return new PopulationSegment { AssetId = _SLAVES_ASSET_ID, NationalityPlayerId = 2, ControlledSinceRound = 1, HealthyCount = healthy };
    }

    private Task<int> AddVillageAsync(int settlementId, long berries, params PopulationSegment[] people)
    {
        return AddVillageAsync(settlementId, berries, networkKey: null, removedOnTurnId: null, people);
    }

    /// <summary>
    /// Writes a finished village with its Structure and bank, holding the given berries and people, and returns the bank's id.
    /// </summary>
    private async Task<int> AddVillageAsync(int settlementId, long berries, Guid? networkKey = null, int? removedOnTurnId = null, params PopulationSegment[] people)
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
            OwnedByPlayerId = _PLAYER_ID,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = 2,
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
            PlayerId = _PLAYER_ID,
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
        string error = await _process.ProcessAsync(new TurnPipelineContextData(TurnPipelineType.EndCampaignRound, _gameId, _ROUND_NUMBER));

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
