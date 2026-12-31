using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.Domestic.Services;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.Application.Features.Technologies.Classes;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Modifiers;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="HarvestSettlementTerritory"/>: which tiles a Settlement draws from at the start of a Round, how much it takes, and what it banks.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The process reads and writes through LINQ and the change tracker only, and the credit service is substituted so the tests assert on
/// the credits it is handed rather than on bank rows.
/// </para>
/// <para>
/// How much one tile yields, and how workers are placed, are pinned without a database in <c>SettlementHarvestCalculatorTests</c> and
/// <c>SettlementWorkAllocationTests</c>. What is tested here is the orchestration: which territory tiles are managed and worked, in what order, what is written back
/// to the expansion order, that nothing is written to the tiles, and the banking.
/// </para>
/// <para>
/// Grassland is Forage 40, Hunt 70, Fodder 20, Wood 40, Stone 40 and needs 40 workers; Coastal is Fish 100 and needs 30; a legacy Desert has Forage 100, no
/// Regeneration Percent, which managed land never needs, and needs 20. The village owns two Grassland tiles, the Coastal and the Desert, which take 130 workers
/// between them, and holds exactly 130 healthy civilians, so every yield is taken in full. The camp holds 50 on one Grassland tile.
/// </para>
/// <para>
/// No Food set is seeded unless a test says so, so auto-selection ranks tiles by materials alone: the second Grassland tile, then the Coastal and the Desert by tile id.
/// </para>
/// </remarks>
[TestFixture]
internal class HarvestSettlementTerritoryTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _OTHER_GAME_ID = 2;
    private const int _PLAYER_ID = 7;
    private const int _OTHER_PLAYER_ID = 8;
    private const int _VILLAGE_ID = 11;
    private const int _CAMP_ID = 12;
    private const int _RAZED_VILLAGE_ID = 13;
    private const int _OTHER_GAME_VILLAGE_ID = 14;
    private const int _VILLAGE_POPULATION = 130;
    private const int _GRASSLAND_REQUIREMENT = 40;
    private const int _COASTAL_REQUIREMENT = 30;
    private const int _DESERT_REQUIREMENT = 20;
    private const int _CIVILIANS_ASSET_ID = 900;
    private const int _SLAVES_ASSET_ID = 901;
    private const int _CURRENT_ROUND_NUMBER = 4;

    private const int _VILLAGE_TILE_ID = 101;
    private const int _VILLAGE_SECOND_TILE_ID = 102;
    private const int _VILLAGE_WATER_TILE_ID = 103;
    private const int _VILLAGE_DESERT_TILE_ID = 104;
    private const int _UNOWNED_TILE_ID = 105;
    private const int _CAMP_TILE_ID = 106;
    private const int _RAZED_VILLAGE_TILE_ID = 107;
    private const int _OTHER_GAME_TILE_ID = 108;

    /// <summary>
    /// A one-row map whose world ids are the tile ids: <c>X + 101</c>, matching the tiles seeded below.
    /// </summary>
    private static readonly CampaignMapGeometry _GEOMETRY = new(CampaignMapOffsetId: 101, Width: 10, Height: 1, WrapsHorizontally: false, WrapsVertically: false);

    private readonly List<AssetCredit> _creditsHandedOver = [];

    private Dictionary<string, int> _assetIdsByCode = [];

    private IAssetBankCreditService _creditService = null!;

    private HarvestSettlementTerritory _process = null!;

    [SetUp]
    public async Task SetUpProcessAsync()
    {
        _creditsHandedOver.Clear();

        await SeedWorldAsync();

        _creditService = Substitute.For<IAssetBankCreditService>();
        StubCreditService(credit => ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: 0)));

        // Substituted, because the Game row the real reader would need is not seeded here. The geometry puts this Game's tiles at X 0-7 of a one-row map whose
        // world ids start at 101, so the river reader finds the rows the tests seed.
        var sightDataReader = Substitute.For<ISightDataReader>();
        sightDataReader
            .GetGeometryAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_GEOMETRY);

        _process = new HarvestSettlementTerritory(
            new PlayerYieldValueReader(),
            new PlayerLabourRequirementReader(),
            new PlayerRationReader(),
            new SustenanceAssetReader(),
            new MaterialAssetReader(),
            new SupplySetMembershipReader(),
            sightDataReader,
            new CampaignRiverReader(),
            new SettlementPatchReader(new MapResourceRegenerationReader(), new PlayerPatchYieldBonusReader(), NullLogger<SettlementPatchReader>.Instance),
            new PlayerExtractionRateReader(),
            _creditService,
            new AssetRoundRecorder(),
            NullLogger<HarvestSettlementTerritory>.Instance);
    }

    [Test, Description("Pins the strip take on a fully worked tile: a berry patch first worked at 1,000 (growth 10%) gives 100 regrowth + 12% of that, banked and recorded, and drops to 780.")]
    public async Task ShouldBankTheStripTakeOfAPatchOnAWorkedTileAsync()
    {
        (int instanceId, int berriesAssetId) = await AddBerryPatchAsync(_VILLAGE_TILE_ID, quantityWhole: 1_000);

        await _process.ProcessAsync(StartRoundContext());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        PlayerAssetProduction production = await context.PlayerAssetProductions.SingleAsync(row => row.SettlementId == _VILLAGE_ID && row.AssetId == berriesAssetId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(220)));
            Assert.That(production.ProducedQuantity, Is.EqualTo(ScaledAmount.FromWhole(220).RawValue));
            Assert.That(await ReadQuantityAsync(instanceId), Is.EqualTo(ScaledAmount.FromWhole(780).RawValue));
        }
    }

    [Test, Description("Pins that a Player's bonuses to one MapResource add up, are rolled from the Game's seed, and reach only what is banked: the patch shrinks as usual and another MapResource gives exactly its normal yield.")]
    public async Task ShouldBankTheRolledYieldBonusWithoutChargingThePatchForItAsync()
    {
        const long GAME_SEED = 20261231;

        (int berriesInstanceId, int berriesAssetId) = await AddBerryPatchAsync(_VILLAGE_TILE_ID, quantityWhole: 1_000);
        int nutsAssetId = await AddPatchAssetAsync("Test.Nuts");
        await AddPatchAsync(_VILLAGE_TILE_ID, "nuts", ExtractionMethod.Gather, quantityWhole: 1_000, (nutsAssetId, true));
        await AddGameAsync(GAME_SEED);
        int berriesTypeId = await AddYieldBonusesAsync(berriesInstanceId, 10, 25);

        await _process.ProcessAsync(StartRoundContext());

        decimal share = PatchYieldBonusRules.RollShare(GAME_SEED, _CURRENT_ROUND_NUMBER, _PLAYER_ID, berriesTypeId);
        long expected = PatchYieldBonusRules.Apply(ScaledAmount.FromWhole(220).RawValue, ScaledPercent.FromWholePercent(35), share);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, berriesAssetId).RawValue, Is.EqualTo(expected).And.GreaterThan(ScaledAmount.FromWhole(220).RawValue));
            Assert.That(CreditedTo(_VILLAGE_ID, nutsAssetId), Is.EqualTo(ScaledAmount.FromWhole(220)));
            Assert.That(await ReadQuantityAsync(berriesInstanceId), Is.EqualTo(ScaledAmount.FromWhole(780).RawValue));
        }
    }

    [Test, Description("Pins that the first harvest records what the patch held and later ones keep it, so the second strips 12% of 1,000 again rather than of the 780 left.")]
    public async Task ShouldStripAShareOfWhatThePatchFirstHeldInEveryLaterRoundAsync()
    {
        (int instanceId, int berriesAssetId) = await AddBerryPatchAsync(_VILLAGE_TILE_ID, quantityWhole: 1_000);

        await _process.ProcessAsync(StartRoundContext());
        await _process.ProcessAsync(StartRoundContext());

        // 220 the first Round, then 78 regrowth + 120.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(418)));
            Assert.That(await ReadFirstWorkedQuantityAsync(instanceId), Is.EqualTo(ScaledAmount.FromWhole(1_000).RawValue));
        }
    }

    [Test, Description("Pins that a patch on a tile nobody works is left alone: 40 workers fill the own tile, so the second Grassland's patch is neither banked nor charged.")]
    public async Task ShouldLeaveAPatchOnAnUnworkedTileUntouchedAsync()
    {
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: _GRASSLAND_REQUIREMENT));
        (int instanceId, int berriesAssetId) = await AddBerryPatchAsync(_VILLAGE_SECOND_TILE_ID, quantityWhole: 1_000);

        await _process.ProcessAsync(StartRoundContext());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, berriesAssetId), Is.EqualTo(ScaledAmount.Zero));
            Assert.That(await ReadQuantityAsync(instanceId), Is.EqualTo(ScaledAmount.FromWhole(1_000).RawValue));
        }
    }

    [Test, Description("Pins that a half-staffed tile takes half its patch's strip take, since one crew works the tile and its patches together: 20 of 40 workers take 110.")]
    public async Task ShouldTakeTheStaffedShareOfAPatchOnAPartlyWorkedTileAsync()
    {
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: 20));
        (int instanceId, int berriesAssetId) = await AddBerryPatchAsync(_VILLAGE_TILE_ID, quantityWhole: 1_000);

        await _process.ProcessAsync(StartRoundContext());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(110)));
            Assert.That(await ReadQuantityAsync(instanceId), Is.EqualTo(ScaledAmount.FromWhole(890).RawValue));
        }
    }

    [Test, Description("Pins that a patch holding less than its take gives what it holds and lands on 0, never below, ready for regeneration to class it dormant.")]
    public async Task ShouldTakeWhatIsLeftAndEmptyAPatchHoldingLessThanItsTakeAsync()
    {
        (int instanceId, int berriesAssetId) = await AddBerryPatchAsync(_VILLAGE_TILE_ID, quantityWhole: 50, firstWorkedWhole: 1_000);

        await _process.ProcessAsync(StartRoundContext());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(50)));
            Assert.That(await ReadQuantityAsync(instanceId), Is.Zero);
        }
    }

    [Test, Description("Pins Timber's split: a rare wood whose share of the take is under one unit stays on the tile, and the common wood drops by exactly what was banked.")]
    public async Task ShouldFellOnlyWholeUnitsOfEachWoodInATimberPatchAsync()
    {
        int oakAssetId = await AddPatchAssetAsync("Test.Oak");
        int logAssetId = await AddPatchAssetAsync("Test.Log");
        int instanceId = await AddTimberPatchAsync(_VILLAGE_TILE_ID, (oakAssetId, 1), (logAssetId, 10_000));

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, long> amounts = await ReadAmountsAsync(instanceId);

        // A take of 500.05 regrowth + 2% of the 10,001 first held: oak's share is 0.07 and stays; the log's is 700.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, oakAssetId), Is.EqualTo(ScaledAmount.Zero));
            Assert.That(CreditedTo(_VILLAGE_ID, logAssetId), Is.EqualTo(ScaledAmount.FromWhole(700)));
            Assert.That(amounts[oakAssetId], Is.EqualTo(ScaledAmount.FromWhole(1).RawValue));
            Assert.That(amounts[logAssetId], Is.EqualTo(ScaledAmount.FromWhole(10_000 - 700).RawValue));
            Assert.That(await ReadFirstWorkedQuantityAsync(instanceId), Is.EqualTo(ScaledAmount.FromWhole(10_001).RawValue));
        }
    }

    [Test, Description("Pins that tools speed the stripping: a +100% Fell modifier doubles Timber's 2% strip rate, so 500 regrowth + 400 is felled rather than 500 + 200.")]
    public async Task ShouldStripFasterWithAnExtractionModifierAsync()
    {
        int logAssetId = await AddPatchAssetAsync("Test.Log");
        await AddTimberPatchAsync(_VILLAGE_TILE_ID, (logAssetId, 10_000));
        await AddExtractionModifierAsync(ExtractionMethod.Fell, percentValue: 100);

        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, logAssetId), Is.EqualTo(ScaledAmount.FromWhole(900)));
    }

    [Test, Description("Pins that a Settlement that could not bank its harvest leaves its patches as they were, since nothing it stripped reached the stores.")]
    public async Task ShouldNotChargeAPatchWhenTheCreditFailsAsync()
    {
        StubCreditService(credit => credit.SettlementId == _VILLAGE_ID
            ? ServiceResult<IReadOnlyList<AssetCreditPlacement>>.NotFound("No bank.")
            : ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: 0)));
        (int instanceId, _) = await AddBerryPatchAsync(_VILLAGE_TILE_ID, quantityWhole: 1_000);

        await _process.ProcessAsync(StartRoundContext());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadQuantityAsync(instanceId), Is.EqualTo(ScaledAmount.FromWhole(1_000).RawValue));
            Assert.That(await ReadFirstWorkedQuantityAsync(instanceId), Is.Null);
        }
    }

    [Test, Description("Pins that auto-selection counts a patch: with no diet, ranking is by materials, and a berry patch's 220 outweighs the second Grassland's 80, so the Desert is picked.")]
    public async Task ShouldPickTheTileWhosePatchMakesItWorthMoreAsync()
    {
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: _GRASSLAND_REQUIREMENT + _DESERT_REQUIREMENT));
        await AddBerryPatchAsync(_VILLAGE_DESERT_TILE_ID, quantityWhole: 1_000);

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        Assert.That(rows.Keys, Is.EquivalentTo(new[] { _VILLAGE_TILE_ID, _VILLAGE_DESERT_TILE_ID }));
    }

    [Test, Description("Pins that a switched-off yield is lost but still paid for: a deer patch whose hides are off banks only its meat and is charged the whole take.")]
    public async Task ShouldChargeTheWholeTakeButBankOnlyTheYieldsSwitchedOnAsync()
    {
        int meatAssetId = await AddPatchAssetAsync("Test.Meat");
        int hidesAssetId = await AddPatchAssetAsync("Test.Hides");
        int instanceId = await AddPatchAsync(_VILLAGE_TILE_ID, "deer", ExtractionMethod.Hunt, quantityWhole: 1_000, (meatAssetId, true), (hidesAssetId, false));

        await _process.ProcessAsync(StartRoundContext());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, meatAssetId), Is.EqualTo(ScaledAmount.FromWhole(145)));
            Assert.That(CreditedTo(_VILLAGE_ID, hidesAssetId), Is.EqualTo(ScaledAmount.Zero));
            Assert.That(await ReadQuantityAsync(instanceId), Is.EqualTo(ScaledAmount.FromWhole(855).RawValue));
        }
    }

    [Test, Description("Production is recorded against the settlement that harvested it, for its owner and the Round, so the Resource Manager can say where an asset came from.")]
    public async Task ShouldRecordTheHarvestAgainstTheSettlementThatProducedItAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        PlayerAssetProduction village = (await ReadProductionAsync(_VILLAGE_ID, SustenanceResource.Forage)).Single();
        PlayerAssetProduction camp = (await ReadProductionAsync(_CAMP_ID, SustenanceResource.Forage)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(village.PlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(village.RoundNumber, Is.EqualTo(_CURRENT_ROUND_NUMBER));
            Assert.That(village.ProducedQuantity, Is.EqualTo(ScaledAmount.FromWhole(180).RawValue));
            Assert.That(village.LostQuantity, Is.Zero);
            Assert.That(camp.ProducedQuantity, Is.EqualTo(ScaledAmount.FromWhole(40).RawValue));
        }
    }

    [Test, Description("A harvest with nowhere to go is still recorded as produced, with the loss beside it, or produced less used would not match the change in stock.")]
    public async Task ShouldRecordTheFullHarvestAndTheLossWhenStorageIsFullAsync()
    {
        StubCreditService(credit => ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: credit.Amount.RawValue)));

        await _process.ProcessAsync(StartRoundContext());

        // The stub answers for the first credit of each call only, so that is the Asset that finds no room.
        AssetCredit unplaced = _creditsHandedOver.First(credit => credit.SettlementId == _VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        PlayerAssetProduction row = await context.PlayerAssetProductions.SingleAsync(p => p.SettlementId == _VILLAGE_ID && p.AssetId == unplaced.AssetId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(row.ProducedQuantity, Is.EqualTo(unplaced.Amount.RawValue));
            Assert.That(row.LostQuantity, Is.EqualTo(unplaced.Amount.RawValue));
        }
    }

    [Test, Description("A settlement that could not bank its harvest records none, since nothing reached the stores, while the others still record theirs.")]
    public async Task ShouldRecordNothingWhenTheCreditFailsAsync()
    {
        StubCreditService(credit => credit.SettlementId == _VILLAGE_ID
            ? ServiceResult<IReadOnlyList<AssetCreditPlacement>>.NotFound("No bank.")
            : ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: 0)));

        await _process.ProcessAsync(StartRoundContext());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadProductionAsync(_VILLAGE_ID, SustenanceResource.Forage), Is.Empty);
            Assert.That(await ReadProductionAsync(_CAMP_ID, SustenanceResource.Forage), Has.Count.EqualTo(1));
        }
    }

    [Test, Description("Pins that managed territory gives its full yield, so the village banks every tile's whole Forage, Hunt and Fodder.")]
    public async Task ShouldCreditTheFullYieldOfEveryTerritoryTileWhenTheVillageIsStaffedAsync()
    {
        string error = await _process.ProcessAsync(StartRoundContext());

        // Two grassland tiles and the desert, which needs no Regeneration Percent since managed land never regrows.
        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40 + 40 + 100)));
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(140)));
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Fodder), Is.EqualTo(ScaledAmount.FromWhole(40)));
        });
    }

    [Test, Description("Pins that every status of person works the fields, so 78 civilians and 52 slaves harvest as 130 civilians do.")]
    public async Task ShouldWorkTheFieldsWithEveryHealthyStatusAsync()
    {
        await SetVillagePeopleAsync(
            Civilians(_PLAYER_ID, healthy: 78),
            new PopulationSegment { AssetId = _SLAVES_ASSET_ID, NationalityPlayerId = _OTHER_PLAYER_ID, ControlledSinceRound = 2, HealthyCount = 52 });

        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40 + 40 + 100)));
    }

    [Test, Description("A group on a short ration works less, so slaves on a quarter ration staff the own tile by their productivity rather than their headcount.")]
    public async Task ShouldWorkFewerTilesWhenTheSlavesAreOnAShortRationAsync()
    {
        const int civilians = _GRASSLAND_REQUIREMENT / 2;
        const int slaves = _GRASSLAND_REQUIREMENT / 2;

        await SetVillagePeopleAsync(
            Civilians(_PLAYER_ID, healthy: civilians),
            new PopulationSegment { AssetId = _SLAVES_ASSET_ID, NationalityPlayerId = _OTHER_PLAYER_ID, ControlledSinceRound = 2, HealthyCount = slaves });
        await SetPopulationRationAsync(_PLAYER_ID, _SLAVES_ASSET_ID, _OTHER_PLAYER_ID, Ration.Quarter);

        await _process.ProcessAsync(StartRoundContext());

        int workforce = RationedWorkforce.Calculate([(civilians, Ration.Full), (slaves, Ration.Quarter)]);
        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(workforce, Is.LessThan(civilians + slaves), "The fixture needs the ration to cost workers.");
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(SettlementHarvestCalculator.CalculateTake(ScaledAmount.FromWhole(40), workforce, _GRASSLAND_REQUIREMENT)));
            Assert.That(rows[_VILLAGE_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.PartiallyHarvested));
        }
    }

    [Test, Description("A ration belongs to whoever holds the people, so after a conquest moves the bank the conqueror's rations set the workforce, not the old owner's.")]
    public async Task ShouldUseTheHoldersRationsWhenTheSettlementChangedHandsAsync()
    {
        await SetVillagePeopleAsync(Civilians(_OTHER_PLAYER_ID, healthy: _GRASSLAND_REQUIREMENT));
        await SetVillageBankHolderAsync(_OTHER_PLAYER_ID);
        await SetPopulationRationAsync(_OTHER_PLAYER_ID, _CIVILIANS_ASSET_ID, _OTHER_PLAYER_ID, Ration.Half);

        await _process.ProcessAsync(StartRoundContext());

        int workforce = RationedWorkforce.Calculate([(_GRASSLAND_REQUIREMENT, Ration.Half)]);

        Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(SettlementHarvestCalculator.CalculateTake(ScaledAmount.FromWhole(40), workforce, _GRASSLAND_REQUIREMENT)));
    }

    [Test, Description("Pins that only the healthy work, so a village whose people are all sick takes nothing from its fields and its own tile reads as Planned.")]
    public async Task ShouldHarvestNothingWhenEveryoneIsSickAsync()
    {
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: 0, sick: _VILLAGE_POPULATION));

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.Zero));
            Assert.That(rows.Keys, Is.EqualTo(new[] { _VILLAGE_TILE_ID }), "Nobody to place, so no tile is picked.");
            Assert.That(rows[_VILLAGE_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.Planned));
        }
    }

    [Test, Description("Pins that workers fill the player's order before any other tile, so 60 workers on Own, Desert, Grassland work the Desert in full and leave the Grassland Planned.")]
    public async Task ShouldFillTheExpansionOrderBeforeAnyOtherTileAsync()
    {
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: _GRASSLAND_REQUIREMENT + _DESERT_REQUIREMENT));
        await SetExpansionOrderAsync(_VILLAGE_TILE_ID, _VILLAGE_DESERT_TILE_ID, _VILLAGE_SECOND_TILE_ID);

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40 + 100)));
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(70)), "Only the own tile's Hunt; the second Grassland is unworked.");
            Assert.That(rows[_VILLAGE_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.Harvested));
            Assert.That(rows[_VILLAGE_DESERT_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.Harvested));
            Assert.That(rows[_VILLAGE_SECOND_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.Planned));
            Assert.That(rows.ContainsKey(_VILLAGE_WATER_TILE_ID), Is.False, "No worker was left over to pick the Coastal tile.");
        }
    }

    [Test, Description("Pins that a tile short of workers yields that share of every resource it offers, so 20 of 40 on Grassland takes half its Forage, Hunt and Wood.")]
    public async Task ShouldTakeTheStaffedShareWhenATileIsShortOfWorkersAsync()
    {
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: _GRASSLAND_REQUIREMENT + 20));
        await SetExpansionOrderAsync(_VILLAGE_TILE_ID, _VILLAGE_SECOND_TILE_ID);

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40 + 20)));
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(70 + 35)));
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(40 + 20)));
            Assert.That(rows[_VILLAGE_SECOND_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.PartiallyHarvested));
        }
    }

    [Test, Description("Pins that an occupied tile in the order keeps its place but takes nobody, so its workers pass on to the next tile in the order.")]
    public async Task ShouldPassOverAnOccupiedTileInTheOrderAsync()
    {
        await OccupyAsync(_VILLAGE_SECOND_TILE_ID);
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: _GRASSLAND_REQUIREMENT + _DESERT_REQUIREMENT));
        await SetExpansionOrderAsync(_VILLAGE_TILE_ID, _VILLAGE_SECOND_TILE_ID, _VILLAGE_DESERT_TILE_ID);

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40 + 100)));
            Assert.That(rows[_VILLAGE_SECOND_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.Planned));
            Assert.That(rows[_VILLAGE_DESERT_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.Harvested));
        }
    }

    [Test, Description("Pins that leftover workers rank tiles by food per worker, not in total: Coastal and Desert both give 100 rations, and the Desert needs fewer workers.")]
    public async Task ShouldPickTheTileWithTheMostFoodPerWorkerWhenWorkersAreLeftOverAsync()
    {
        // Forage and Fish are eaten, Hunt is not.
        await SeedDietAsync(SustenanceResource.Forage, SustenanceResource.Fish);
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: _GRASSLAND_REQUIREMENT + _DESERT_REQUIREMENT));

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rows.Keys, Is.EquivalentTo(new[] { _VILLAGE_TILE_ID, _VILLAGE_DESERT_TILE_ID }));
            Assert.That(rows[_VILLAGE_DESERT_TILE_ID].ExpansionOrder, Is.EqualTo(2));
            Assert.That(rows[_VILLAGE_DESERT_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.Harvested));
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40 + 100)));
        }
    }

    [Test, Description("Pins that Auto rows are picked afresh: whatever was Auto before, a harvest leaves the rows it would with none, and Player and Excluded tiles as they were.")]
    public async Task ShouldPickAutoTilesAfreshWhateverWasAutoBeforeAsync(
        [Values] SettlementTileSelection? second,
        [Values] SettlementTileSelection? water,
        [Values] SettlementTileSelection? desert)
    {
        (int TileId, SettlementTileSelection? Selection)[] before = [(_VILLAGE_SECOND_TILE_ID, second), (_VILLAGE_WATER_TILE_ID, water), (_VILLAGE_DESERT_TILE_ID, desert)];

        await SeedDietAsync(SustenanceResource.Forage, SustenanceResource.Fish);
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: _GRASSLAND_REQUIREMENT + _COASTAL_REQUIREMENT));

        await SetExpansionOrderAsync([_VILLAGE_TILE_ID, .. TilesOf(SettlementTileSelection.Player), .. TilesOf(SettlementTileSelection.Auto), .. TilesOf(SettlementTileSelection.Excluded)]);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            foreach (SettlementExpansionTile row in await context.SettlementExpansionTiles.Where(row => row.CampaignMapId != _VILLAGE_TILE_ID).ToListAsync())
            {
                row.Selection = before.Single(tile => tile.TileId == row.CampaignMapId).Selection!.Value;
                row.ExpansionOrder = row.Selection == SettlementTileSelection.Excluded ? null : row.ExpansionOrder;
            }

            await context.SaveChangesAsync();
        }

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.SettlementExpansionTiles.RemoveRange(await context.SettlementExpansionTiles.Where(row => row.Selection == SettlementTileSelection.Auto).ToListAsync());
            await context.SaveChangesAsync();
        }

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rowsWithNoneBefore = await ReadExpansionRowsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rows.Values.Select(Describe), Is.EquivalentTo(rowsWithNoneBefore.Values.Select(Describe)));
            Assert.That(OrderedTiles(SettlementTileSelection.Player), Is.EqualTo(new[] { _VILLAGE_TILE_ID }.Concat(TilesOf(SettlementTileSelection.Player))));
            Assert.That(OrderedTiles(SettlementTileSelection.Excluded), Is.EquivalentTo(TilesOf(SettlementTileSelection.Excluded)));
        }

        // Highest id first, so a stored order never happens to match the tie-break.
        IEnumerable<int> TilesOf(SettlementTileSelection selection) => before.Where(tile => tile.Selection == selection).Select(tile => tile.TileId).OrderDescending();

        IEnumerable<int> OrderedTiles(SettlementTileSelection selection) =>
            rows.Values.Where(row => row.Selection == selection).OrderBy(row => row.ExpansionOrder).Select(row => row.CampaignMapId);

        static (int, int?, SettlementExpansionStatus, SettlementTileSelection) Describe(SettlementExpansionTile row) =>
            (row.CampaignMapId, row.ExpansionOrder, row.Status, row.Selection);
    }

    [TestCase(_VILLAGE_SECOND_TILE_ID, _GRASSLAND_REQUIREMENT, Description = "Pins that excluding a tile leaves spare exactly the workers it would have taken: a Grassland.")]
    [TestCase(_VILLAGE_DESERT_TILE_ID, _DESERT_REQUIREMENT, Description = "Pins that excluding a tile leaves spare exactly the workers it would have taken: a Desert.")]
    [TestCase(_VILLAGE_WATER_TILE_ID, _COASTAL_REQUIREMENT, Description = "Pins that excluding a tile leaves spare exactly the workers it would have taken: a Coastal tile.")]
    public async Task ShouldLeaveAnExcludedTilesWorkersSpareAsync(int excludedTileId, int requirement)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.SettlementExpansionTiles.Add(new SettlementExpansionTile
            {
                SettlementId = _VILLAGE_ID,
                CampaignMapId = excludedTileId,
                ExpansionOrder = null,
                Status = SettlementExpansionStatus.Planned,
                Selection = SettlementTileSelection.Excluded
            });

            await context.SaveChangesAsync();
        }

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        await using AscendantEmpireContext readContext = await DbFactory.CreateDbContextAsync();
        Settlement village = await readContext.Settlements.SingleAsync(settlement => settlement.Id == _VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rows[excludedTileId].Selection, Is.EqualTo(SettlementTileSelection.Excluded));
            Assert.That(rows[excludedTileId].ExpansionOrder, Is.Null);
            Assert.That(rows.Values.Where(row => row.Status == SettlementExpansionStatus.Planned).Select(row => row.CampaignMapId), Is.EqualTo(new[] { excludedTileId }));
            Assert.That(village.SpareWorkers, Is.EqualTo(requirement), "130 workers fully work all four tiles, so only the excluded one's are left.");
        }
    }

    [Test, Description("Pins that an auto-pick is written as Auto after the player's picks, so the page can tell the game's tiles from the player's.")]
    public async Task ShouldAppendTheAutoPickAfterThePlayersPicksAsync()
    {
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: _GRASSLAND_REQUIREMENT + _DESERT_REQUIREMENT + _GRASSLAND_REQUIREMENT));
        await SetExpansionOrderAsync(_VILLAGE_TILE_ID, _VILLAGE_DESERT_TILE_ID);

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        // With no Food set the ranking falls to materials, where the second Grassland's Wood and Stone lead.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(rows[_VILLAGE_SECOND_TILE_ID].Selection, Is.EqualTo(SettlementTileSelection.Auto));
            Assert.That(rows[_VILLAGE_DESERT_TILE_ID].Selection, Is.EqualTo(SettlementTileSelection.Player));
            Assert.That(rows[_VILLAGE_SECOND_TILE_ID].ExpansionOrder, Is.EqualTo(3));
            Assert.That(rows[_VILLAGE_SECOND_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.Harvested));
            Assert.That(rows.ContainsKey(_VILLAGE_WATER_TILE_ID), Is.False);
        }
    }

    [Test, Description("Pins that a settlement completed before the order existed gets its own tile's row as 1, so the order it reads back is the one the harvest worked.")]
    public async Task ShouldWriteTheOwnTileRowWhenNoneIsStoredAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rows[_VILLAGE_TILE_ID].ExpansionOrder, Is.EqualTo(1));
            Assert.That(rows.Values.Select(row => row.ExpansionOrder), Is.Unique);
            Assert.That(rows.Values.Select(row => row.Status), Is.All.EqualTo(SettlementExpansionStatus.Harvested), "130 workers fully work all four tiles.");
        }
    }

    [Test, Description("Pins that the owner's labour modifier lowers the requirement, so at -50% Grassland 40 workers fully work both Grassland tiles.")]
    public async Task ShouldApplyTheOwnersLabourModifierAsync()
    {
        await AddLabourModifierAsync(_PLAYER_ID, BiomeType.Grassland, percentValue: -50);
        await SetVillagePeopleAsync(Civilians(_PLAYER_ID, healthy: _GRASSLAND_REQUIREMENT));
        await SetExpansionOrderAsync(_VILLAGE_TILE_ID, _VILLAGE_SECOND_TILE_ID);

        await _process.ProcessAsync(StartRoundContext());

        Dictionary<int, SettlementExpansionTile> rows = await ReadExpansionRowsAsync(_VILLAGE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(80)));
            Assert.That(rows[_VILLAGE_SECOND_TILE_ID].Status, Is.EqualTo(SettlementExpansionStatus.Harvested));
        }
    }

    [Test, Description("Pins that a harvest writes nothing to the tile, since managed land never depletes.")]
    public async Task ShouldWriteNoTakenWhenItHarvestsAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.CampaignMapDepletions.AnyAsync(), Is.False);
    }

    [Test, Description("Pins that a Taken already on a managed tile neither reduces the harvest nor is added to, so the toolbar figure is what is banked.")]
    public async Task ShouldIgnoreAnExistingTakenWhenTheTileIsManagedAsync()
    {
        await AddDepletionAsync(_VILLAGE_TILE_ID, forageTaken: ScaledAmount.FromWhole(35).RawValue);

        await _process.ProcessAsync(StartRoundContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_VILLAGE_TILE_ID);

        Assert.Multiple(() =>
        {
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(180)));
            Assert.That(depletion.ForageTaken, Is.EqualTo(ScaledAmount.FromWhole(35).RawValue));
        });
    }

    [Test, Description("Pins that an occupied territory tile is wild and is not harvested.")]
    public async Task ShouldSkipTheTileWhenItIsOccupiedAsync()
    {
        await OccupyAsync(_VILLAGE_SECOND_TILE_ID);

        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(70)), "Only the unoccupied grassland tile gives Hunt.");
    }

    [Test, Description("Pins that a territory tile with a Battle on it is Disputed and is not harvested, while a concluded Battle does not stop it.")]
    public async Task ShouldSkipTheTileWhenABattleIsBeingFoughtOnItAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Battles.AddRange(
                new Battle { Id = 1, GameId = _GAME_ID, CampaignMapTileId = _VILLAGE_TILE_ID, CommencedAtRoundNumber = 1, OriginalTileStatus = TileOwnershipStatus.Owned, RowVersion = [] },
                new Battle { Id = 2, GameId = _GAME_ID, CampaignMapTileId = _VILLAGE_SECOND_TILE_ID, CommencedAtRoundNumber = 1, ConcludedAtRoundNumber = 2, OriginalTileStatus = TileOwnershipStatus.Owned, RowVersion = [] });
            await context.SaveChangesAsync();
        }

        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(70)));
    }

    [Test, Description("Pins that only the settlement's own territory is harvested, so unowned ground is never drawn on.")]
    public async Task ShouldHarvestNoTileWhenItIsNotInTheSettlementsTerritoryAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        // The village's two grassland tiles and the camp's one; the unowned grassland tile adds nothing.
        Assert.That(_creditsHandedOver.Where(credit => credit.AssetId == _assetIdsByCode[SustenanceResourceAssets.CodesByResource[SustenanceResource.Hunt]])
            .Aggregate(ScaledAmount.Zero, (total, credit) => total + credit.Amount), Is.EqualTo(ScaledAmount.FromWhole(70 * 3)));
    }

    [Test, Description("Pins that a camp harvests the single tile it stands on, in full since its 50 civilians cover the tile's 40, the other 10 being spare.")]
    public async Task ShouldHarvestOnlyItsOwnTileWhenTheSettlementIsACampAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Assert.Multiple(() =>
        {
            Assert.That(CreditedTo(_CAMP_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40)));
            Assert.That(CreditedTo(_CAMP_ID, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(70)));
            Assert.That(_creditsHandedOver.Where(credit => credit.SettlementId == _CAMP_ID).Select(credit => credit.PlayerId), Is.All.EqualTo(_OTHER_PLAYER_ID));
        });
    }

    [Test, Description("Pins that settlements in other Games are untouched, since the start-of-Round pipeline is game-scoped rather than player-scoped.")]
    public async Task ShouldHarvestNothingWhenTheSettlementBelongsToAnotherGameAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Assert.That(_creditsHandedOver.Any(credit => credit.SettlementId == _OTHER_GAME_VILLAGE_ID), Is.False);
    }

    [Test, Description("Pins that an owned water tile is harvested for its Fish, so no rule is needed to tell a coastal territory from a landlocked one.")]
    public async Task ShouldCreditTheFishWhenTheTerritoryTileIsWaterAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Fish), Is.EqualTo(ScaledAmount.FromWhole(100)));
    }

    [Test, Description("Pins that a razed settlement harvests nothing, its territory having been abandoned with it.")]
    public async Task ShouldHarvestNothingWhenTheSettlementsStructureIsRemovedAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Assert.That(_creditsHandedOver.Any(credit => credit.SettlementId == _RAZED_VILLAGE_ID), Is.False);
    }

    [Test, Description("Pins that a settlement still being built harvests nothing even where tiles already carry it, since it is not a settlement yet.")]
    public async Task ShouldHarvestNothingWhenTheSettlementIsStillUnderConstructionAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            StructureInstance structure = await context.StructureInstances.FirstAsync(row => row.Id == 101);
            context.Entry(structure).Property(row => row.CompletedOnTurnId).CurrentValue = null;
            await context.SaveChangesAsync();
        }

        await _process.ProcessAsync(StartRoundContext());

        Assert.Multiple(() =>
        {
            Assert.That(_creditsHandedOver.Any(credit => credit.SettlementId == _VILLAGE_ID), Is.False);
            Assert.That(_creditsHandedOver.Any(credit => credit.SettlementId == _CAMP_ID), Is.True, "The finished camp still harvests.");
        });
    }

    [Test, Description("Pins that one settlement whose credit fails does not stop the others harvesting, so a missing bank cannot block a Round.")]
    public async Task ShouldHarvestTheOtherSettlementsWhenOneSettlementsCreditFailsAsync()
    {
        StubCreditService(credit => credit.SettlementId == _VILLAGE_ID
            ? ServiceResult<IReadOnlyList<AssetCreditPlacement>>.NotFound("That settlement has no bank.")
            : ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: 0)));

        string error = await _process.ProcessAsync(StartRoundContext());

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty, "A settlement that cannot bank its harvest is not a reason to refuse the Round.");
            Assert.That(CreditedTo(_CAMP_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40)), "The camp still harvests.");
        });
    }

    [Test, Description("Pins that a full network is a success carrying an unplaced figure, since an overflowing store must not refuse a Round.")]
    public async Task ShouldSucceedWhenTheNetworkIsFullAndNothingCouldBePlacedAsync()
    {
        StubCreditService(credit => ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(Placements(credit, rawUnplaced: credit.Amount.RawValue)));

        string error = await _process.ProcessAsync(StartRoundContext());

        Assert.That(error, Is.Empty);
    }

    [Test, Description("Pins that a territory tile's materials are banked at the owner's yield, which with no modifiers is the biome's base value, every Round.")]
    public async Task ShouldCreditTheBiomesMaterialBaseValuesWhenTheTileHasThemAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        // Two grassland tiles at 40 each; the coastal and desert tiles hold neither.
        Assert.Multiple(() =>
        {
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(80)));
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Stone), Is.EqualTo(ScaledAmount.FromWhole(80)));
        });
    }

    [Test, Description("Pins that a material the biome does not have is not credited, so an absent seam banks nothing rather than zero.")]
    public async Task ShouldCreditNothingWhenTheBiomeHasNoValueForTheMaterialAsync()
    {
        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Bone), Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("Pins that a material whose Asset is missing from the catalogue is skipped and the rest of the harvest still lands.")]
    public async Task ShouldHarvestTheOtherMaterialsWhenOneMaterialsAssetIsNotSeededAsync()
    {
        await RemoveAssetAsync(MaterialResourceAssets.CodesByResource[MaterialResource.Stone]);

        string error = await _process.ProcessAsync(StartRoundContext());

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(80)));
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(180)));
        });
    }

    [Test, Description("Pins that the owner's yield modifier is read per material, so +100% Stone doubles Stone and leaves Wood at the base.")]
    public async Task ShouldApplyTheOwnersYieldModifierPerMaterialAsync()
    {
        await AddYieldModifierAsync(_PLAYER_ID, TileResource.Stone, percentValue: 100);

        await _process.ProcessAsync(StartRoundContext());

        Assert.Multiple(() =>
        {
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Stone), Is.EqualTo(ScaledAmount.FromWhole(160)));
            Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(80)));
        });
    }

    [Test, Description("Pins that a fully worked tile gives its whole raised yield with no per-worker cap, so +900% Wood banks 400 a Grassland tile.")]
    public async Task ShouldTakeTheWholeRaisedYieldWhenTheTileIsFullyWorkedAsync()
    {
        await AddYieldModifierAsync(_PLAYER_ID, TileResource.Wood, percentValue: 900);

        await _process.ProcessAsync(StartRoundContext());

        Assert.That(CreditedTo(_VILLAGE_ID, MaterialResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(2 * 400)));
    }

    [Test, Description("A Settlement's harvest teaches no foraging, because a village would otherwise earn it every Round without the Player doing anything.")]
    public async Task ShouldEarnNoExperienceForTheForageHarvestedAsync()
    {
        await using (AscendantEmpireContext seedContext = await DbFactory.CreateDbContextAsync())
        {
            seedContext.ExperienceTypes.Add(new ExperienceType
            {
                Code = ExperienceTypeCodes.EXTRACTION_FORAGING,
                DisplayName = "Foraging",
                IconPath = "/experience/foraging.png",
                SortOrder = 10
            });

            await seedContext.SaveChangesAsync();
        }

        await _process.ProcessAsync(StartRoundContext());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CreditedTo(_VILLAGE_ID, SustenanceResource.Forage), Is.GreaterThan(ScaledAmount.Zero));
            Assert.That(await context.PendingExperienceAccruals.AnyAsync(), Is.False);
        }
    }

    private async Task OccupyAsync(int tileId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        CampaignMap tile = await context.CampaignMaps.FirstAsync(row => row.CampaignMapId == tileId);
        tile.OccupiedByPlayerId = _OTHER_PLAYER_ID;

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Stores the village's expansion order as the player would save it: the tiles numbered from 1, the own tile Harvested and the rest Planned.
    /// </summary>
    private async Task SetExpansionOrderAsync(params int[] tileIds)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.SettlementExpansionTiles.AddRange(tileIds.Select((tileId, index) => new SettlementExpansionTile
        {
            SettlementId = _VILLAGE_ID,
            CampaignMapId = tileId,
            ExpansionOrder = index + 1,
            Status = tileId == _VILLAGE_TILE_ID ? SettlementExpansionStatus.Harvested : SettlementExpansionStatus.Planned
        }));

        await context.SaveChangesAsync();
    }

    private async Task<Dictionary<int, SettlementExpansionTile>> ReadExpansionRowsAsync(int settlementId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.SettlementExpansionTiles.Where(row => row.SettlementId == settlementId).ToDictionaryAsync(row => row.CampaignMapId);
    }

    private async Task AddLabourModifierAsync(int playerId, BiomeType biome, int percentValue)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerLabourModifiers.Add(new PlayerLabourModifier
        {
            GameId = _GAME_ID,
            PlayerId = playerId,
            SourceType = ModifierSourceType.Technology,
            SourceId = 1,
            BiomeTypeId = biome,
            PercentValue = ScaledPercent.FromWholePercent(percentValue).RawValue
        });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Gives the human body a Food set of the named resources, each at one per ration, so auto-selection can price a tile's food.
    /// </summary>
    private async Task SeedDietAsync(params SustenanceResource[] eaten)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var supplySet = new SupplySet { Code = "human-food", DisplayName = "Human Food", SupplyType = SupplyType.Food };
        var human = new UnitComponent { Code = UnitComponentSeedData.HUMAN_BODY_CODE, DisplayName = "Human", ComponentType = ComponentType.Body };

        context.SupplySets.Add(supplySet);
        context.UnitComponents.Add(human);

        await context.SaveChangesAsync();

        context.SupplySetAssets.AddRange(eaten.Select(resource => new SupplySetAsset
        {
            SupplySetId = supplySet.Id,
            AssetId = _assetIdsByCode[SustenanceResourceAssets.CodesByResource[resource]],
            AmountPerUnit = ScaledAmount.Scale
        }));

        context.UnitComponentSupplyRequirements.Add(new UnitComponentSupplyRequirement { UnitComponentId = human.Id, SupplySetId = supplySet.Id, Quantity = 1_000 });

        await context.SaveChangesAsync();
    }

    private async Task<List<PlayerAssetProduction>> ReadProductionAsync(int settlementId, SustenanceResource resource)
    {
        int assetId = _assetIdsByCode[SustenanceResourceAssets.CodesByResource[resource]];

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerAssetProductions.Where(row => row.SettlementId == settlementId && row.AssetId == assetId).ToListAsync();
    }

    private async Task AddYieldModifierAsync(int playerId, TileResource resource, int percentValue)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerYieldModifiers.Add(new PlayerYieldModifier
        {
            GameId = _GAME_ID,
            PlayerId = playerId,
            SourceType = ModifierSourceType.Technology,
            SourceId = 1,
            Resource = resource,
            PercentValue = ScaledPercent.FromWholePercent(percentValue).RawValue
        });

        await context.SaveChangesAsync();
    }

    private async Task<int> AddPatchAssetAsync(string code)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var asset = new Asset { Code = code, DisplayName = code, IconPath = "/resources/other/placeholder.svg", IsGradedAsset = false, SortOrder = 0, StorageClassId = 1 };
        context.Assets.Add(asset);

        await context.SaveChangesAsync();

        return asset.Id;
    }

    /// <summary>
    /// A discovered berry patch on the tile: one berry per unit, a ceiling of 1,000 and 10% growth.
    /// </summary>
    private async Task<(int InstanceId, int BerriesAssetId)> AddBerryPatchAsync(int tileId, int quantityWhole, int? firstWorkedWhole = null)
    {
        int berriesAssetId = await AddPatchAssetAsync("Test.Berries");
        int instanceId = await AddPatchAsync(tileId, "berries", ExtractionMethod.Gather, quantityWhole, (berriesAssetId, true));

        if (firstWorkedWhole is int firstWorked)
        {
            await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
            (await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId)).FirstWorkedQuantity = ScaledAmount.FromWhole(firstWorked).RawValue;
            await context.SaveChangesAsync();
        }

        return (instanceId, berriesAssetId);
    }

    /// <summary>
    /// A discovered single-quantity patch on the tile, one of each yield per unit, with a ceiling of 1,000 and 10% growth on every biome the world seeds.
    /// </summary>
    private async Task<int> AddPatchAsync(int tileId, string code, ExtractionMethod method, int quantityWhole, params (int AssetId, bool IsEnabledByDefault)[] yields)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        MapResourceType type = BuildPatchType(code, method, isDistribution: false, ceilingWhole: 1_000, growthPercentage: 0.10m);
        type.Yields = [.. yields.Select(yield => new MapResourceTypeYield { AssetId = yield.AssetId, AmountPerUnit = ScaledAmount.Scale, IsEnabledByDefault = yield.IsEnabledByDefault })];

        context.MapResourceTypes.Add(type);
        await context.SaveChangesAsync();

        return await AddDiscoveredInstanceAsync(context, tileId, type.Id, ScaledAmount.FromWhole(quantityWhole).RawValue);
    }

    /// <summary>
    /// A discovered Timber Distribution on the tile holding the given woods, with a ceiling of 20,000 and 5% growth.
    /// </summary>
    private async Task<int> AddTimberPatchAsync(int tileId, params (int AssetId, int AmountWhole)[] woods)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        MapResourceType type = BuildPatchType("timber", ExtractionMethod.Fell, isDistribution: true, ceilingWhole: 20_000, growthPercentage: 0.05m);
        context.MapResourceTypes.Add(type);
        await context.SaveChangesAsync();

        int instanceId = await AddDiscoveredInstanceAsync(context, tileId, type.Id, quantityRaw: null);

        context.MapResourceInstanceAmounts.AddRange(woods.Select(wood => new MapResourceInstanceAmount
        {
            GameId = _GAME_ID,
            MapResourceInstanceId = instanceId,
            AssetId = wood.AssetId,
            Amount = ScaledAmount.FromWhole(wood.AmountWhole).RawValue
        }));

        await context.SaveChangesAsync();

        return instanceId;
    }

    private static MapResourceType BuildPatchType(string code, ExtractionMethod method, bool isDistribution, long ceilingWhole, decimal growthPercentage)
    {
        return new MapResourceType
        {
            Code = code,
            DisplayName = code,
            Category = new MapResourceCategory { Code = $"{code}-category", DisplayName = "Category", SortOrder = 1 },
            SortOrder = 1,
            IsRenewable = true,
            IsDistribution = isDistribution,
            ExtractionMethod = method,
            DiscoveryLikelihood = 1m,
            Habitats =
            [
                .. new[] { BiomeType.Grassland, BiomeType.Coastal, BiomeType.Desert }.Select(biome => new MapResourceHabitat
                {
                    BiomeTypeId = biome,
                    MaximumQuantity = ScaledAmount.FromWhole(ceilingWhole).RawValue,
                    GrowthPercentage = growthPercentage
                })
            ]
        };
    }

    private static async Task<int> AddDiscoveredInstanceAsync(AscendantEmpireContext context, int tileId, int mapResourceTypeId, long? quantityRaw)
    {
        var instance = new MapResourceInstance
        {
            GameId = _GAME_ID,
            CampaignMapId = tileId,
            MapResourceTypeId = mapResourceTypeId,
            Slot = MapResourceInstance.MIN_SLOT,
            Quantity = quantityRaw,
            CreatedOnRound = 1
        };

        context.MapResourceInstances.Add(instance);
        await context.SaveChangesAsync();

        context.PlayerKnownMapResources.Add(new PlayerKnownMapResource { GameId = _GAME_ID, PlayerId = _PLAYER_ID, MapResourceInstanceId = instance.Id, DiscoveredOnRound = 1 });
        await context.SaveChangesAsync();

        return instance.Id;
    }

    private async Task AddExtractionModifierAsync(ExtractionMethod method, int percentValue)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerExtractionModifiers.Add(new PlayerExtractionModifier
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            SourceType = ModifierSourceType.Technology,
            SourceId = 1,
            ExtractionMethod = method,
            PercentValue = ScaledPercent.FromWholePercent(percentValue).RawValue
        });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// The Game's own row, which only a harvest with a yield bonus reads.
    /// </summary>
    private async Task AddGameAsync(long seed)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.GameIndex.Add(new GameIndex
        {
            Id = _GAME_ID,
            GameName = "Harvest",
            NumberOfPlayers = 1,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = seed,
            BattleMapSize = 50,
            MapWidth = 10,
            MapHeight = 1
        });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Gives the Player one yield bonus per figure to the instance's MapResourceType, each from its own Technology, and returns the type's id.
    /// </summary>
    private async Task<int> AddYieldBonusesAsync(int instanceId, params int[] maximumBonusPercents)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int mapResourceTypeId = await context.MapResourceInstances.Where(instance => instance.Id == instanceId).Select(instance => instance.MapResourceTypeId).SingleAsync();

        context.PlayerMapResourceModifiers.AddRange(maximumBonusPercents.Select((percent, index) => new PlayerMapResourceModifier
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            SourceType = ModifierSourceType.Technology,
            SourceId = index + 1,
            MapResourceTypeId = mapResourceTypeId,
            Target = MapResourceModifierTarget.MaximumYieldBonus,
            FlatValue = ScaledPercent.FromWholePercent(percent).RawValue
        }));

        await context.SaveChangesAsync();

        return mapResourceTypeId;
    }

    private async Task<long?> ReadFirstWorkedQuantityAsync(int instanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.MapResourceInstances.Where(instance => instance.Id == instanceId).Select(instance => instance.FirstWorkedQuantity).SingleAsync();
    }

    private async Task<long?> ReadQuantityAsync(int instanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.MapResourceInstances.Where(instance => instance.Id == instanceId).Select(instance => instance.Quantity).SingleAsync();
    }

    private async Task<Dictionary<int, long>> ReadAmountsAsync(int instanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.MapResourceInstanceAmounts.Where(amount => amount.MapResourceInstanceId == instanceId).ToDictionaryAsync(amount => amount.AssetId, amount => amount.Amount);
    }

    /// <summary>
    /// What the process asked to be credited to one Settlement for one Asset, summed across its territory.
    /// </summary>
    private ScaledAmount CreditedTo(int settlementId, int assetId)
    {
        return _creditsHandedOver
            .Where(credit => credit.SettlementId == settlementId && credit.AssetId == assetId)
            .Aggregate(ScaledAmount.Zero, (total, credit) => total + credit.Amount);
    }

    private TurnPipelineContextData StartRoundContext() =>
        new(TurnPipelineType.StartCampaignRound, _GAME_ID, _CURRENT_ROUND_NUMBER) { SharedDbContext = OpenCallersContext() };

    /// <summary>
    /// What the process asked to be credited to one Settlement for one sustenance resource, summed across its territory.
    /// </summary>
    private ScaledAmount CreditedTo(int settlementId, SustenanceResource resource)
    {
        int assetId = _assetIdsByCode[SustenanceResourceAssets.CodesByResource[resource]];

        return _creditsHandedOver
            .Where(credit => credit.SettlementId == settlementId && credit.AssetId == assetId)
            .Aggregate(ScaledAmount.Zero, (total, credit) => total + credit.Amount);
    }

    /// <summary>
    /// What the process asked to be credited to one Settlement for one material resource, summed across its territory.
    /// </summary>
    private ScaledAmount CreditedTo(int settlementId, MaterialResource resource)
    {
        int assetId = _assetIdsByCode[MaterialResourceAssets.CodesByResource[resource]];

        return _creditsHandedOver
            .Where(credit => credit.SettlementId == settlementId && credit.AssetId == assetId)
            .Aggregate(ScaledAmount.Zero, (total, credit) => total + credit.Amount);
    }

    /// <summary>
    /// Makes the substituted credit service answer per credit, and records every credit it was handed.
    /// </summary>
    private void StubCreditService(Func<AssetCredit, ServiceResult<IReadOnlyList<AssetCreditPlacement>>> answer)
    {
        _creditService
            .CreditAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<IReadOnlyList<AssetCredit>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                IReadOnlyList<AssetCredit> credits = call.ArgAt<IReadOnlyList<AssetCredit>>(1);
                _creditsHandedOver.AddRange(credits);

                // The first credit's verdict stands for the call, which is enough: the process calls once per Settlement.
                return credits.Count == 0
                    ? ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed([])
                    : answer(credits[0]);
            });
    }

    private static IReadOnlyList<AssetCreditPlacement> Placements(AssetCredit credit, long rawUnplaced) =>
        [new AssetCreditPlacement(credit, StorageClassId: 1, RawPlaced: credit.Amount.RawValue - rawUnplaced, RawUnplaced: rawUnplaced)];

    /// <summary>
    /// Takes one Asset back out of the catalogue, standing in for a resource nothing has seeded an Asset for.
    /// </summary>
    private async Task RemoveAssetAsync(string code)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Asset asset = await context.Assets.FirstAsync(row => row.Code == code);

        context.Assets.Remove(asset);

        await context.SaveChangesAsync();
    }

    private async Task<CampaignMapDepletion> ReloadDepletionAsync(int tileId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.CampaignMapDepletions.FirstAsync(row => row.CampaignMapId == tileId);
    }

    private async Task AddDepletionAsync(int tileId, long forageTaken)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignMapDepletions.Add(new CampaignMapDepletion
        {
            CampaignMapId = tileId,
            GameId = _GAME_ID,
            ForageTaken = forageTaken
        });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Writes the biome catalogue, the Assets the harvest banks into, the tiles, and the four Settlements the tests draw on.
    /// </summary>
    private async Task SeedWorldAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var flat = new CampaignGeography
        {
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Name = "Flat",
            MovementCost = 1m,
            IsWater = false,
            IsTraversable = true,
            MapEditorIcon = null,
            IsPaintableOnCampaignMap = true
        };

        var grassland = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Grassland,
            Name = "Grassland",
            MovementCost = 1m,
            IsWater = false,
            IsTraversable = true,
            MapEditorHtmlColor = "#7cb342",
            RegenerationPercent = 0.25m,
            LabourRequirement = _GRASSLAND_REQUIREMENT,
            BaseForageValue = ScaledAmount.FromWhole(40).RawValue,
            BaseHuntValue = ScaledAmount.FromWhole(70).RawValue,
            BaseFishValue = null,
            BaseFodderValue = ScaledAmount.FromWhole(20).RawValue,
            BaseWoodValue = ScaledAmount.FromWhole(40).RawValue,
            BaseStoneValue = ScaledAmount.FromWhole(40).RawValue,
            BaseBoneValue = null
        };

        var coastal = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Coastal,
            Name = "Coastal",
            MovementCost = 1m,
            IsWater = true,
            IsTraversable = true,
            MapEditorHtmlColor = "#1565c0",
            RegenerationPercent = 0.25m,
            LabourRequirement = _COASTAL_REQUIREMENT,
            BaseForageValue = null,
            BaseHuntValue = null,
            BaseFishValue = ScaledAmount.FromWhole(100).RawValue,
            BaseFodderValue = null
        };

        // Saved before the biome validator required a Regeneration Percent wherever there is a sustenance base.
        var legacyDesert = new CampaignBiome
        {
            BiomeTypeId = BiomeType.Desert,
            Name = "Desert",
            MovementCost = 1m,
            IsWater = false,
            IsTraversable = true,
            MapEditorHtmlColor = "#e0c068",
            RegenerationPercent = null,
            LabourRequirement = _DESERT_REQUIREMENT,
            BaseForageValue = ScaledAmount.FromWhole(100).RawValue
        };

        context.CampaignGeographies.Add(flat);
        context.CampaignBiomes.AddRange(grassland, coastal, legacyDesert);

        context.CampaignMaps.AddRange(
            BuildTile(_VILLAGE_TILE_ID, _GAME_ID, x: 0, grassland, flat, _PLAYER_ID, _VILLAGE_ID),
            BuildTile(_VILLAGE_SECOND_TILE_ID, _GAME_ID, x: 1, grassland, flat, _PLAYER_ID, _VILLAGE_ID),
            BuildTile(_VILLAGE_WATER_TILE_ID, _GAME_ID, x: 2, coastal, flat, _PLAYER_ID, _VILLAGE_ID),
            BuildTile(_VILLAGE_DESERT_TILE_ID, _GAME_ID, x: 3, legacyDesert, flat, _PLAYER_ID, _VILLAGE_ID),
            BuildTile(_UNOWNED_TILE_ID, _GAME_ID, x: 4, grassland, flat, ownerPlayerId: null, ownerSettlementId: null),
            BuildTile(_CAMP_TILE_ID, _GAME_ID, x: 5, grassland, flat, _OTHER_PLAYER_ID, _CAMP_ID),
            BuildTile(_RAZED_VILLAGE_TILE_ID, _GAME_ID, x: 6, grassland, flat, _PLAYER_ID, _RAZED_VILLAGE_ID),
            BuildTile(_OTHER_GAME_TILE_ID, _OTHER_GAME_ID, x: 7, grassland, flat, _PLAYER_ID, _OTHER_GAME_VILLAGE_ID));

        context.StructureInstances.AddRange(
            BuildStructure(id: 101, _GAME_ID, _VILLAGE_TILE_ID, _PLAYER_ID, removedOnTurnId: null),
            BuildStructure(id: 102, _GAME_ID, _CAMP_TILE_ID, _OTHER_PLAYER_ID, removedOnTurnId: null),
            BuildStructure(id: 103, _GAME_ID, _RAZED_VILLAGE_TILE_ID, _PLAYER_ID, removedOnTurnId: 9),
            BuildStructure(id: 104, _OTHER_GAME_ID, _OTHER_GAME_TILE_ID, _PLAYER_ID, removedOnTurnId: null));

        context.Settlements.AddRange(
            BuildSettlement(_VILLAGE_ID, _GAME_ID, structureInstanceId: 101, _PLAYER_ID, SettlementTier.Village),
            BuildSettlement(_CAMP_ID, _GAME_ID, structureInstanceId: 102, _OTHER_PLAYER_ID, SettlementTier.Camp),
            BuildSettlement(_RAZED_VILLAGE_ID, _GAME_ID, structureInstanceId: 103, _PLAYER_ID, SettlementTier.Village),
            BuildSettlement(_OTHER_GAME_VILLAGE_ID, _OTHER_GAME_ID, structureInstanceId: 104, _PLAYER_ID, SettlementTier.Village));

        context.AssetBanks.AddRange(
            BuildBank(_VILLAGE_ID, _PLAYER_ID, Civilians(_PLAYER_ID, healthy: _VILLAGE_POPULATION)),
            BuildBank(_CAMP_ID, _OTHER_PLAYER_ID, Civilians(_OTHER_PLAYER_ID, healthy: 50)),
            BuildBank(_RAZED_VILLAGE_ID, _PLAYER_ID, Civilians(_PLAYER_ID, healthy: _VILLAGE_POPULATION)),
            BuildBank(_OTHER_GAME_VILLAGE_ID, _PLAYER_ID, Civilians(_PLAYER_ID, healthy: _VILLAGE_POPULATION)));

        context.Assets.AddRange(BuildHarvestableAssets());

        await context.SaveChangesAsync();

        _assetIdsByCode = await context.Assets.ToDictionaryAsync(asset => asset.Code, asset => asset.Id);
    }

    /// <summary>
    /// An Asset for every sustenance and material resource, so nothing the harvest takes is left unbanked for want of a catalogue row.
    /// </summary>
    private static IEnumerable<Asset> BuildHarvestableAssets()
    {
        string[] codes =
        [
            .. SustenanceResourceAssets.CodesByResource.Values,
            .. MaterialResourceAssets.CodesByResource.Values
        ];

        return codes.Select(code => new Asset
        {
            Code = code,
            DisplayName = code,
            IconPath = "/resources/other/placeholder.svg",
            IsGradedAsset = false,
            SortOrder = 0,
            StorageClassId = 1
        });
    }

    private static CampaignMap BuildTile(
        int tileId,
        int gameId,
        int x,
        CampaignBiome biome,
        CampaignGeography geography,
        int? ownerPlayerId,
        int? ownerSettlementId)
    {
        return new CampaignMap
        {
            CampaignMapId = tileId,
            GameId = gameId,
            XCoord = x,
            YCoord = 0,
            BiomeTypeId = biome.BiomeTypeId,
            CampaignMapGeographyTypeId = geography.CampaignMapGeographyTypeId,
            OwnedByPlayerId = ownerPlayerId,
            OwnedBySettlementId = ownerSettlementId,
            Biome = biome,
            Geography = geography,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        };
    }

    private static StructureInstance BuildStructure(int id, int gameId, int campaignMapTileId, int ownedByPlayerId, int? removedOnTurnId)
    {
        return new StructureInstance
        {
            Id = id,
            GameId = gameId,
            CampaignMapTileId = campaignMapTileId,
            StructureId = 1,
            SlotType = TileSlotType.Primary,
            OwnedByPlayerId = ownedByPlayerId,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = 2,
            RemovedOnTurnId = removedOnTurnId
        };
    }

    private static AssetBank BuildBank(int settlementId, int playerId, params PopulationSegment[] people)
    {
        return new AssetBank
        {
            PlayerId = playerId,
            Kind = AssetBankKind.Settlement,
            SettlementId = settlementId,
            NetworkKey = Guid.NewGuid(),
            PopulationSegments = [.. people]
        };
    }

    private static PopulationSegment Civilians(int nationalityPlayerId, int healthy, int sick = 0)
    {
        return new PopulationSegment { AssetId = _CIVILIANS_ASSET_ID, NationalityPlayerId = nationalityPlayerId, HealthyCount = healthy, SickCount = sick };
    }

    /// <summary>
    /// Replaces the village's people with the given segments.
    /// </summary>
    private async Task SetVillagePeopleAsync(params PopulationSegment[] people)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        AssetBank bank = await context.AssetBanks.Include(b => b.PopulationSegments).SingleAsync(b => b.SettlementId == _VILLAGE_ID);

        context.PopulationSegments.RemoveRange(bank.PopulationSegments);
        bank.PopulationSegments = [.. people];

        await context.SaveChangesAsync();
    }

    private async Task SetPopulationRationAsync(int playerId, int assetId, int nationalityPlayerId, Ration ration)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerPopulationRations.Add(new PlayerPopulationRation { PlayerId = playerId, AssetId = assetId, NationalityPlayerId = nationalityPlayerId, Ration = ration });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Moves the village's bank, and the people in it, to another holder, as a conquest does; the Structure keeps its owner.
    /// </summary>
    private async Task SetVillageBankHolderAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        AssetBank bank = await context.AssetBanks.SingleAsync(b => b.SettlementId == _VILLAGE_ID);
        bank.PlayerId = playerId;

        await context.SaveChangesAsync();
    }

    private static Settlement BuildSettlement(int id, int gameId, int structureInstanceId, int foundingPlayerId, SettlementTier tier)
    {
        return new Settlement
        {
            Id = id,
            GameId = gameId,
            StructureInstanceId = structureInstanceId,
            FoundingPlayerId = foundingPlayerId,
            Tier = tier,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        };
    }
}
