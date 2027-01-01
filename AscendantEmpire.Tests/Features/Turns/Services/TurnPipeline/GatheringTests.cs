using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.Domestic.Services;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Technologies.Classes;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndTurn;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Modifiers;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Tests.Features.Maps.Shared;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="Gathering"/>: which Forces feed at the end of a Turn, what they take from their tile, and what is handed on about the ones that went short.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The process reads and writes through LINQ and the change tracker only, and projects the Forces to scalars rather than materialising them. The
/// Player's values come from the real <see cref="PlayerYieldValueReader"/>, so a modifier here is applied exactly as in play; the underfed resolver is substituted, so
/// what it is given can be inspected.
/// </para>
/// <para>
/// The split arithmetic is pinned separately, without a database, in <c>FoodExtractionCalculatorTests</c> and <c>ShortfallAllocatorTests</c>. What is tested here is the
/// orchestration around it.
/// </para>
/// <para>
/// The catalogue has Grassland (Forage 400, Hunt 200, no Fish, Fodder 1,000) and Ocean (Fish 300 only). There are two Grassland tiles and one Ocean tile.
/// </para>
/// </remarks>
[TestFixture]
internal class GatheringTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 1;
    private const int _OTHER_PLAYER_ID = 2;
    private const int _GRASSLAND_TILE_ID = 101;
    private const int _OTHER_GRASSLAND_TILE_ID = 102;
    private const int _OCEAN_TILE_ID = 103;
    private const int _CURRENT_ROUND_NUMBER = 4;
    private const int _PLAYER_TURN_ID = 77;
    private const long _RAW_FORAGE_PER_POINT = Gathering.FORAGE_PER_EXPERIENCE_POINT * ScaledAmount.Scale;

    /// <summary>
    /// A one-row map whose world ids are the tile ids: <c>X + 101</c>, matching the tiles seeded below.
    /// </summary>
    private static readonly CampaignMapGeometry _GEOMETRY = new(CampaignMapOffsetId: 101, Width: 4, Height: 1, WrapsHorizontally: false, WrapsVertically: false);

    private IUnderfedForceResolver _underfedForceResolver = null!;
    private Gathering _process = null!;

    /// <summary>
    /// The catalogue the Forces here eat from, and the design they are built on: one ration per individual, so a Force's need is its individuals.
    /// </summary>
    private FoodDesignSeed.FoodDesign _design = null!;

    /// <summary>
    /// An Asset no food set holds, for the patch that is not food.
    /// </summary>
    private const int _UNEATABLE_ASSET_ID = 9_999;

    [SetUp]
    public async Task SetUpProcessAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            var flat = new CampaignGeography 
            { 
                CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat, 
                Name = "Flat", MovementCost = 1m, 
                IsWater = false, 
                IsTraversable = true, 
                MapEditorIcon = null, 
                IsPaintableOnCampaignMap = true 
            };
            
            var deepWater = new CampaignGeography 
            { 
                CampaignMapGeographyTypeId = CampaignMapGeographyType.DeepWater, 
                Name = "Deep Water", 
                MovementCost = 1m, 
                IsWater = true, 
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
                BaseForageValue = ScaledAmount.FromWhole(400).RawValue,
                BaseHuntValue = ScaledAmount.FromWhole(200).RawValue,
                BaseFishValue = null,
                BaseRiverFishValue = ScaledAmount.FromWhole(15).RawValue,
                BaseFodderValue = ScaledAmount.FromWhole(1_000).RawValue
            };

            var ocean = new CampaignBiome
            {
                BiomeTypeId = BiomeType.Ocean,
                Name = "Ocean",
                MovementCost = 1m,
                IsWater = true,
                IsTraversable = true,
                MapEditorHtmlColor = "#1565c0",
                BaseForageValue = null,
                BaseHuntValue = null,
                BaseFishValue = ScaledAmount.FromWhole(300).RawValue,
                BaseFodderValue = null
            };

            context.CampaignGeographies.AddRange(flat, deepWater);
            context.CampaignBiomes.AddRange(grassland, ocean);

            context.CampaignMaps.AddRange(
                BuildTile(_GRASSLAND_TILE_ID, x: 0, grassland, flat),
                BuildTile(_OTHER_GRASSLAND_TILE_ID, x: 1, grassland, flat),
                BuildTile(_OCEAN_TILE_ID, x: 2, ocean, deepWater));

            await context.SaveChangesAsync();

            _design = await FoodDesignSeed.SeedAsync(context);
        }

        _underfedForceResolver = Substitute.For<IUnderfedForceResolver>();

        // Substituted, because the Game row the real reader would need is not seeded here. The geometry puts the three tiles at X 0-2 of a one-row map whose world ids
        // start at 101, so the river reader finds the rows the tests seed.
        var sightDataReader = Substitute.For<ISightDataReader>();
        sightDataReader
            .GetGeometryAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<CancellationToken>())
            .Returns(_GEOMETRY);

        _process = new Gathering(
            new PlayerYieldValueReader(),
            new SustenanceAssetReader(),
            new SupplySetMembershipReader(),
            new PlayerRationReader(),
            new TileFoodStockReader(),
            new FoodConsumptionService(NullLogger<FoodConsumptionService>.Instance),
            new CarriedFoodConsumptionService(new AssetRoundRecorder(), NullLogger<CarriedFoodConsumptionService>.Instance),
            _underfedForceResolver,
            sightDataReader,
            new CampaignRiverReader(),
            new ExperienceAllocator(NullLogger<ExperienceAllocator>.Instance),
            NullLogger<Gathering>.Instance);
    }

    #region The feed

    [Test, Description("The first feed on a tile creates its depletion row, splitting the need across Forage and Hunt in proportion to what each has.")]
    public async Task ShouldCreateTheDepletionRowAndAddToTakenOnTheFirstFeedAsync()
    {
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        string error = await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Empty);
            Assert.That(depletion.GameId, Is.EqualTo(_GAME_ID));
            Assert.That(depletion.ForageTaken, Is.EqualTo(66_667));
            Assert.That(depletion.HuntTaken, Is.EqualTo(33_333));
            Assert.That(depletion.FishTaken, Is.Zero);
            Assert.That(depletion.FodderTaken, Is.Zero, "Fodder is for animals, and men do not eat it.");
        }
    }

    [Test, Description("A tile already fed on adds to what was taken before, since Taken persists between Turns and is shared by everyone.")]
    public async Task ShouldAddToTheExistingTakenOnALaterFeedAsync()
    {
        await AddDepletionAsync(_GRASSLAND_TILE_ID, forageTaken: 100_000, huntTaken: 50_000, fedOnRound: 1);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 90);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        // 300 Forage and 150 Hunt were left, so 90 splits 60 / 30.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(depletion.ForageTaken, Is.EqualTo(160_000));
            Assert.That(depletion.HuntTaken, Is.EqualTo(80_000));
        }
    }

    [Test, Description("A Player whose modifier raises their Hunt value reaches food a base Player cannot, and goes without less on a stripped tile.")]
    public async Task ShouldLetAPlayerWithAModifierReachMoreFoodAsync()
    {
        // Stripped at base values: 400 Forage and 200 Hunt already taken.
        await AddDepletionAsync(_GRASSLAND_TILE_ID, forageTaken: 400_000, huntTaken: 200_000, fedOnRound: 1);
        await AddHuntModifierAsync(flatWhole: 50);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);
        ForceFeedingResult result = SingleResolvedResult();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(depletion.HuntTaken, Is.EqualTo(250_000), "The Player's surplus of 50 Hunt was theirs to take.");
            Assert.That(result.Fed, Is.EqualTo(ScaledAmount.FromWhole(50)));
            Assert.That(result.Shortfall, Is.EqualTo(ScaledAmount.FromWhole(50)));
        }
    }

    [Test, Description("A water tile's pool is Fish alone, so a Force at sea never takes Forage or Hunt.")]
    public async Task ShouldTakeOnlyFishOnAWaterTileAsync()
    {
        await AddForceAsync(unitInstanceId: 1, _OCEAN_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_OCEAN_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(depletion.FishTaken, Is.EqualTo(100_000));
            Assert.That(depletion.ForageTaken, Is.Zero);
            Assert.That(depletion.HuntTaken, Is.Zero);
        }
    }

    [Test, Description("A tile is marked fed on this Round even when it had nothing left to take, because the marker records presence and a bare tile must not refill under a Force.")]
    public async Task ShouldMarkTheTileFedOnEvenWhenNothingIsAvailableAsync()
    {
        await AddDepletionAsync(_GRASSLAND_TILE_ID, forageTaken: 400_000, huntTaken: 200_000, fedOnRound: 1);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(depletion.FedOnRound, Is.EqualTo(_CURRENT_ROUND_NUMBER));
            Assert.That(depletion.ForageTaken, Is.EqualTo(400_000), "Nothing more could be taken.");
            Assert.That(depletion.HuntTaken, Is.EqualTo(200_000));
        }
    }

    [Test, Description("Forces in a Battle, wiped-out Forces and other Players' Forces do not feed, so none of them leaves a depletion row behind.")]
    public async Task ShouldIgnoreForcesInBattleWipedOutOrBelongingToAnotherPlayerAsync()
    {
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100, battleId: 900);
        await AddForceAsync(unitInstanceId: 2, _OTHER_GRASSLAND_TILE_ID, troops: 0);
        await AddForceAsync(unitInstanceId: 3, _OCEAN_TILE_ID, troops: 100, playerId: _OTHER_PLAYER_ID);

        string error = await _process.ProcessAsync(EndTurnContext());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Empty);
            Assert.That(await context.CampaignMapDepletions.AnyAsync(), Is.False);
            await _underfedForceResolver.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default, default, default, default, default!, default);
        }
    }

    [Test, Description("Forces sharing a tile feed from one pool, and its shortfall is shared in proportion to their troops, so every Force on the tile goes equally short.")]
    public async Task ShouldHandTheResolverEachForcesShareOfTheShortfallAsync()
    {
        // 400 Forage and 200 Hunt available; 800 troops need 800, so the tile is 200 short.
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 600);
        await AddForceAsync(unitInstanceId: 2, _GRASSLAND_TILE_ID, troops: 200);

        await _process.ProcessAsync(EndTurnContext());

        IReadOnlyCollection<ForceFeedingResult> results = ResolvedResults();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(results, Is.EquivalentTo(
            [
                new ForceFeedingResult(1, _GRASSLAND_TILE_ID, ScaledAmount.FromWhole(600), ScaledAmount.FromWhole(450), ScaledAmount.FromWhole(150)),
                new ForceFeedingResult(2, _GRASSLAND_TILE_ID, ScaledAmount.FromWhole(200), ScaledAmount.FromWhole(150), ScaledAmount.FromWhole(50))
            ]));

            await _underfedForceResolver.Received(1).ResolveAsync(
                Arg.Any<AscendantEmpireContext>(),
                _GAME_ID,
                _PLAYER_ID,
                _CURRENT_ROUND_NUMBER,
                _PLAYER_TURN_ID,
                Arg.Any<IReadOnlyCollection<ForceFeedingResult>>(),
                Arg.Any<CancellationToken>());
        }
    }

    [Test, Description("An end-of-Turn context carrying no Player Id fails the pipeline rather than feeding every Player's Forces in the Game.")]
    public async Task ShouldFailWhenTheContextCarriesNoPlayerAsync()
    {
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        string error = await _process.ProcessAsync(new TurnPipelineContextData(TurnPipelineType.EndCampaignTurn, _GAME_ID, _CURRENT_ROUND_NUMBER) { SharedDbContext = OpenCallersContext() });

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Not.Empty);
            Assert.That(await context.CampaignMapDepletions.AnyAsync(), Is.False, "Nothing was fed.");
        }
    }

    #endregion

    #region Appetite

    [Test, Description("A Force's need comes from its compiled food requirement, so a design that eats more takes more off the tile.")]
    public async Task ShouldTakeNeedFromCompiledRequirementAsync()
    {
        int hungryDesignId = await AddDesignAsync(foodQuantity: 2_000);

        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100, unitTemplateId: hungryDesignId);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        Assert.That(
            depletion.ForageTaken + depletion.HuntTaken,
            Is.EqualTo(ScaledAmount.FromWhole(200).RawValue),
            "Two rations an individual is twice the need, and the Assets cost 1.0 apiece.");
    }

    [Test, Description("A design that states no food need eats nothing, which is not the same as a tile having nothing to give.")]
    public async Task ShouldNotFeedADesignThatNeedsNoFoodAsync()
    {
        int fastingDesignId = await AddDesignAsync(foodQuantity: null);

        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100, unitTemplateId: fastingDesignId);

        await _process.ProcessAsync(EndTurnContext());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.CampaignMapDepletions.AnyAsync(), Is.False, "Nothing fed, so not even the fed-on marker was written.");
    }

    [Test, Description("Healthy and injured individuals each eat a full ration, a wound being no cheaper to feed.")]
    public async Task ShouldFeedInjuredIndividualsAtTheFullRateAsync()
    {
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 60, injured: 40);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        Assert.That(
            depletion.ForageTaken + depletion.HuntTaken,
            Is.EqualTo(ScaledAmount.FromWhole(100).RawValue),
            "A hundred individuals eat a hundred rations however many of them are wounded.");
    }

    #endregion

    #region MapResources

    [Test, Description("A berry patch on the tile is eaten alongside the biome, and the patch's own quantity is what pays for it.")]
    public async Task ShouldEatFromAMapResourcePatchOnTheTileAsync()
    {
        int instanceId = await AddBerryPatchAsync(_GRASSLAND_TILE_ID, quantity: 600);

        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 120);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);
        long? quantityLeft = await PatchQuantityAsync(instanceId);

        using (Assert.EnterMultipleScope())
        {
            // Forage 400, Hunt 200 and 600 berries feed 1,200 between them, so a need of 120 is a tenth of each.
            Assert.That(quantityLeft, Is.EqualTo(ScaledAmount.FromWhole(540).RawValue), "The patch bore its share of the need and lost that much quantity.");
            Assert.That(depletion.ForageTaken, Is.EqualTo(ScaledAmount.FromWhole(40).RawValue));
            Assert.That(depletion.HuntTaken, Is.EqualTo(ScaledAmount.FromWhole(20).RawValue));
        }
    }

    [Test, Description("A patch whose Asset the Force's food set does not hold is not food, so timber on the tile is left where it stands.")]
    public async Task ShouldNotEatAPatchOutsideTheFoodSetAsync()
    {
        int instanceId = await AddBerryPatchAsync(_GRASSLAND_TILE_ID, quantity: 600, assetId: _UNEATABLE_ASSET_ID);

        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 120);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await PatchQuantityAsync(instanceId), Is.EqualTo(ScaledAmount.FromWhole(600).RawValue));
            Assert.That(depletion.ForageTaken + depletion.HuntTaken, Is.EqualTo(ScaledAmount.FromWhole(120).RawValue), "The whole need came off the biome instead.");
        }
    }

    #endregion

    #region Rivers

    [Test, Description("Forces on a riverbank eat its Fish too: a Large river puts 30 Fish on dry Grassland, and the feed draws on it alongside Forage and Hunt.")]
    public async Task ShouldFeedFromTheFishARiverPutsOnALandTileAsync()
    {
        await SetRiverAsync(_GRASSLAND_TILE_ID, RiverWidth.Large);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(depletion.FishTaken, Is.GreaterThan(0), "The river's Fish is in the pool, so some of the need comes out of it.");
            Assert.That(
                depletion.ForageTaken + depletion.HuntTaken + depletion.FishTaken,
                Is.EqualTo(ScaledAmount.FromWhole(100).RawValue),
                "The whole need is still met, only split three ways instead of two.");
        }
    }

    [Test, Description("A dry land tile is unchanged by the rule: with no river there is no Fish in its pool and none is taken.")]
    public async Task ShouldNotFeedFromFishOnADryLandTileAsync()
    {
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        Assert.That(depletion.FishTaken, Is.Zero);
    }

    #endregion

    #region Carried food

    [Test, Description("A Force the tile cannot fill eats its own load for the rest, so it reaches the resolver fed in full and starves for nothing.")]
    public async Task ShouldEatItsOwnLoadForWhatTheTileCouldNotCoverAsync()
    {
        int berriesAssetId = _design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE];

        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 1_000);
        await AddUnitBankAsync(unitInstanceId: 1, new Dictionary<int, long> { [berriesAssetId] = 500 });

        await _process.ProcessAsync(EndTurnContext());

        ForceFeedingResult result = SingleResolvedResult();

        using (Assert.EnterMultipleScope())
        {
            // Grassland offers 600 against a need of 1,000, so 400 rations of berries go with it.
            Assert.That(result.Shortfall, Is.EqualTo(ScaledAmount.Zero), "The load covered what the tile could not.");
            Assert.That(result.Fed, Is.EqualTo(ScaledAmount.FromWhole(1_000)));
            Assert.That(await CarriedQuantityAsync(unitInstanceId: 1, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(100).RawValue));
        }
    }

    [Test, Description("The tile is stripped before a load is touched, so the patch standing on it goes first and the load pays only the remainder.")]
    public async Task ShouldStripTheTileBeforeEatingTheLoadAsync()
    {
        int berriesAssetId = _design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE];
        int instanceId = await AddBerryPatchAsync(_GRASSLAND_TILE_ID, quantity: 100);

        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 1_000);
        await AddUnitBankAsync(unitInstanceId: 1, new Dictionary<int, long> { [berriesAssetId] = 500 });

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(depletion.ForageTaken, Is.EqualTo(ScaledAmount.FromWhole(400).RawValue), "Forage was taken to the last ration before the load was opened.");
            Assert.That(depletion.HuntTaken, Is.EqualTo(ScaledAmount.FromWhole(200).RawValue));
            Assert.That(await PatchQuantityAsync(instanceId), Is.Zero, "The patch went the same way, and for the same reason.");
            Assert.That(await CarriedQuantityAsync(unitInstanceId: 1, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(200).RawValue), "Only the 300 the tile was short cost the load.");
        }
    }

    [Test, Description("A load holding nothing the Force's food set prices is not food, so the Force goes as short as if it carried nothing at all.")]
    public async Task ShouldNotEatALoadOutsideTheFoodSetAsync()
    {
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 1_000);
        await AddUnitBankAsync(unitInstanceId: 1, new Dictionary<int, long> { [_UNEATABLE_ASSET_ID] = 500 });

        await _process.ProcessAsync(EndTurnContext());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(SingleResolvedResult().Shortfall, Is.EqualTo(ScaledAmount.FromWhole(400)));
            Assert.That(await CarriedQuantityAsync(unitInstanceId: 1, _UNEATABLE_ASSET_ID), Is.EqualTo(ScaledAmount.FromWhole(500).RawValue));
        }
    }

    #endregion

    [Test, Description("A Force on its own Settlement's territory eats from that Settlement's bank, then its network, then its own load, and leaves the tile untouched.")]
    public async Task ShouldFeedFromTheSettlementBankThenNetworkThenCargoWhenOnOwnTerritoryAsync()
    {
        int berriesAssetId = _design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE];
        var networkKey = Guid.NewGuid();

        await SetOwnershipAsync(_GRASSLAND_TILE_ID, _PLAYER_ID, ownedBySettlementId: 50, occupiedByPlayerId: null);
        await AddSettlementBankAsync(settlementId: 50, networkKey, berriesAssetId, quantity: 300);
        await AddSettlementBankAsync(settlementId: 51, networkKey, berriesAssetId, quantity: 300);
        await AddSettlementBankAsync(settlementId: 52, Guid.NewGuid(), berriesAssetId, quantity: 300);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 1_000);
        await AddUnitBankAsync(unitInstanceId: 1, new Dictionary<int, long> { [berriesAssetId] = 500 });

        await _process.ProcessAsync(EndTurnContext());

        ForceFeedingResult result = SingleResolvedResult();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Fed, Is.EqualTo(ScaledAmount.FromWhole(1_000)));
            Assert.That(result.Shortfall, Is.EqualTo(ScaledAmount.Zero));
            Assert.That(await SettlementQuantityAsync(50, berriesAssetId), Is.Null, "The territory's own bank is emptied first.");
            Assert.That(await SettlementQuantityAsync(51, berriesAssetId), Is.Null, "Then its network.");
            Assert.That(await SettlementQuantityAsync(52, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(300).RawValue), "A bank off the network is out of reach.");
            Assert.That(await CarriedQuantityAsync(unitInstanceId: 1, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(100).RawValue), "The load pays the last 400.");
            Assert.That(await context.CampaignMapDepletions.AnyAsync(), Is.False, "Managed land is neither charged nor marked fed on.");
        }
    }

    [Test, Description("A Force on a short ration eats that share of its need, so it takes that much less off the tile it stands on.")]
    public async Task ShouldTakeLessOffTheTileWhenTheForcesAreOnAShortRationAsync()
    {
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);
        await SetForceRationAsync(Ration.Half);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        Assert.That(depletion.ForageTaken + depletion.HuntTaken, Is.EqualTo(RationEffects.ScaleMeal(ScaledAmount.FromWhole(100), Ration.Half).RawValue));
    }

    [Test, Description("The ration is the Force's need wherever it feeds, so on its own territory it draws only that share from the Settlement's bank.")]
    public async Task ShouldDrawTheRationedNeedFromTheSettlementBankAsync()
    {
        int berriesAssetId = _design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE];

        await SetOwnershipAsync(_GRASSLAND_TILE_ID, _PLAYER_ID, ownedBySettlementId: 50, occupiedByPlayerId: null);
        await AddSettlementBankAsync(settlementId: 50, Guid.NewGuid(), berriesAssetId, quantity: 1_000);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 1_000);
        await SetForceRationAsync(Ration.Half);

        await _process.ProcessAsync(EndTurnContext());

        ScaledAmount need = RationEffects.ScaleMeal(ScaledAmount.FromWhole(1_000), Ration.Half);
        ForceFeedingResult result = SingleResolvedResult();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Fed, Is.EqualTo(need));
            Assert.That(result.Shortfall, Is.EqualTo(ScaledAmount.Zero));
            Assert.That(await SettlementQuantityAsync(50, berriesAssetId), Is.EqualTo((ScaledAmount.FromWhole(1_000) - need).RawValue));
        }
    }

    [Test, Description("What Forces eat out of Settlement banks is the Player's usage for the Round, in one row however many Forces and banks; what they eat of their own load is not.")]
    public async Task ShouldRecordOnlyWhatCameOutOfSettlementBanksAsUsageAsync()
    {
        int berriesAssetId = _design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE];
        var networkKey = Guid.NewGuid();

        await SetOwnershipAsync(_GRASSLAND_TILE_ID, _PLAYER_ID, ownedBySettlementId: 50, occupiedByPlayerId: null);
        await AddSettlementBankAsync(settlementId: 50, networkKey, berriesAssetId, quantity: 150);
        await AddSettlementBankAsync(settlementId: 51, networkKey, berriesAssetId, quantity: 100);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 200);
        await AddForceAsync(unitInstanceId: 2, _GRASSLAND_TILE_ID, troops: 100);
        await AddUnitBankAsync(unitInstanceId: 2, new Dictionary<int, long> { [berriesAssetId] = 500 });

        await _process.ProcessAsync(EndTurnContext());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerAssetUsage usage = await context.PlayerAssetUsages.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(usage.PlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(usage.RoundNumber, Is.EqualTo(_CURRENT_ROUND_NUMBER));
            Assert.That(usage.AssetId, Is.EqualTo(berriesAssetId));
            Assert.That(usage.UsedQuantity, Is.EqualTo(ScaledAmount.FromWhole(250).RawValue));
            Assert.That(await CarriedQuantityAsync(unitInstanceId: 2, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(450).RawValue), "The load paid the last 50.");
        }
    }

    [Test, Description("A Force on its own territory whose Settlement bank holds nothing eats its whole need from its own load, and the tile is still not eaten.")]
    public async Task ShouldFeedFromCargoWhenOwnTerritoryBanksAreEmptyAsync()
    {
        int berriesAssetId = _design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE];

        await SetOwnershipAsync(_GRASSLAND_TILE_ID, _PLAYER_ID, ownedBySettlementId: 50, occupiedByPlayerId: null);
        await AddSettlementBankAsync(settlementId: 50, Guid.NewGuid(), berriesAssetId, quantity: 0);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);
        await AddUnitBankAsync(unitInstanceId: 1, new Dictionary<int, long> { [berriesAssetId] = 150 });

        await _process.ProcessAsync(EndTurnContext());

        ForceFeedingResult result = SingleResolvedResult();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Fed, Is.EqualTo(ScaledAmount.FromWhole(100)));
            Assert.That(result.Shortfall, Is.EqualTo(ScaledAmount.Zero));
            Assert.That(await CarriedQuantityAsync(unitInstanceId: 1, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(50).RawValue));
            Assert.That(await context.CampaignMapDepletions.AnyAsync(), Is.False);
        }
    }

    [Test, Description("Off Settlement territory no bank is in reach, however full: the Force eats off the tile, and the bank and its load are untouched.")]
    public async Task ShouldReachNoBankWhenTheOwnTileIsNotSettlementTerritoryAsync()
    {
        int berriesAssetId = _design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE];

        await SetOwnershipAsync(_GRASSLAND_TILE_ID, _PLAYER_ID, ownedBySettlementId: null, occupiedByPlayerId: null);
        await AddSettlementBankAsync(settlementId: 50, Guid.NewGuid(), berriesAssetId, quantity: 1_000);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);
        await AddUnitBankAsync(unitInstanceId: 1, new Dictionary<int, long> { [berriesAssetId] = 50 });

        await _process.ProcessAsync(EndTurnContext());

        ForceFeedingResult result = SingleResolvedResult();
        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Fed, Is.EqualTo(ScaledAmount.FromWhole(100)));
            Assert.That(await SettlementQuantityAsync(50, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(1_000).RawValue), "The bank is out of reach.");
            Assert.That(depletion.ForageTaken, Is.EqualTo(66_667), "The tile feeds the Force.");
            Assert.That(await CarriedQuantityAsync(unitInstanceId: 1, berriesAssetId), Is.EqualTo(ScaledAmount.FromWhole(50).RawValue), "The load is kept for country with nothing.");
        }
    }

    [Test, Description("A Force on land its Player owns by structure, with no Settlement bank at all and no load, eats off the tile rather than starving.")]
    public async Task ShouldFeedFromTheTileWhenThePlayerHasNoSettlementBankAsync()
    {
        await SetOwnershipAsync(_GRASSLAND_TILE_ID, _PLAYER_ID, ownedBySettlementId: null, occupiedByPlayerId: null);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(SingleResolvedResult().Shortfall, Is.EqualTo(ScaledAmount.Zero));
            Assert.That(depletion.ForageTaken, Is.EqualTo(66_667));
        }
    }

    [Test, Description("A Force on its own territory with empty banks and no load goes wholly short, and the tile is still not eaten.")]
    public async Task ShouldGoShortRatherThanEatTheTileWhenOwnBanksAreEmptyAsync()
    {
        await SetOwnershipAsync(_GRASSLAND_TILE_ID, _PLAYER_ID, ownedBySettlementId: 50, occupiedByPlayerId: null);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(SingleResolvedResult().Shortfall, Is.EqualTo(ScaledAmount.FromWhole(100)));
            Assert.That(await context.CampaignMapDepletions.AnyAsync(), Is.False);
        }
    }

    [Test, Description("An occupied tile is wild, so the occupier's Force depletes it like any other land.")]
    public async Task ShouldDepleteTheTileWhenTheOccupierFeedsOnItAsync()
    {
        await SetOwnershipAsync(_GRASSLAND_TILE_ID, _OTHER_PLAYER_ID, ownedBySettlementId: 50, occupiedByPlayerId: _PLAYER_ID);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(depletion.ForageTaken, Is.EqualTo(66_667));
            Assert.That(depletion.FedOnRound, Is.EqualTo(_CURRENT_ROUND_NUMBER));
        }
    }

    [Test, Description("A Force on another Player's managed land feeds as on wild land, the interim gap until occupation is written.")]
    public async Task ShouldDepleteTheTileWhenItIsAnotherPlayersManagedLandAsync()
    {
        await SetOwnershipAsync(_GRASSLAND_TILE_ID, _OTHER_PLAYER_ID, ownedBySettlementId: 50, occupiedByPlayerId: null);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        Assert.That(depletion.ForageTaken, Is.EqualTo(66_667));
    }

    [Test, Description("Living off the land teaches foraging in proportion to the Forage taken, and a part-earned point is not paid.")]
    public async Task ShouldEarnForagingExperienceForTheForageTakenFromTheTileAsync()
    {
        await AddForagingExperienceTypeAsync();
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ForagingPointsAsync(), Is.EqualTo(depletion.ForageTaken / _RAW_FORAGE_PER_POINT));
            Assert.That(depletion.ForageTaken % _RAW_FORAGE_PER_POINT, Is.Not.Zero, "The take must leave a remainder for the rounding to drop.");
        }
    }

    [Test, Description("The Player's whole take is rounded once, so Forces too small to earn a point apart still earn one between them.")]
    public async Task ShouldTotalTheForageAcrossForcesBeforeRoundingAsync()
    {
        await AddForagingExperienceTypeAsync();
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: Gathering.FORAGE_PER_EXPERIENCE_POINT);
        await AddForceAsync(unitInstanceId: 2, _OTHER_GRASSLAND_TILE_ID, troops: Gathering.FORAGE_PER_EXPERIENCE_POINT);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion first = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);
        CampaignMapDepletion second = await ReloadDepletionAsync(_OTHER_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.ForageTaken, Is.LessThan(_RAW_FORAGE_PER_POINT));
            Assert.That(second.ForageTaken, Is.LessThan(_RAW_FORAGE_PER_POINT));
            Assert.That(await ForagingPointsAsync(), Is.EqualTo(1));
        }
    }

    [Test, Description("Only the tile's own Forage teaches foraging, so a Force fed wholly by Hunt, a berry patch and its own load earns nothing.")]
    public async Task ShouldEarnNothingForHuntPatchesOrCargoAsync()
    {
        const int CARRIED = 5_000;
        int berriesAssetId = _design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE];

        await AddForagingExperienceTypeAsync();
        await AddDepletionAsync(_GRASSLAND_TILE_ID, forageTaken: 400_000, huntTaken: 0, fedOnRound: 1);
        int patchId = await AddBerryPatchAsync(_GRASSLAND_TILE_ID, quantity: 50);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 500);
        await AddUnitBankAsync(unitInstanceId: 1, new Dictionary<int, long> { [berriesAssetId] = CARRIED });

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(depletion.HuntTaken, Is.Positive);
            Assert.That(await PatchQuantityAsync(patchId), Is.Zero);
            Assert.That(await CarriedQuantityAsync(unitInstanceId: 1, berriesAssetId), Is.LessThan(ScaledAmount.FromWhole(CARRIED).RawValue));
            Assert.That(await ForagingPointsAsync(), Is.Null);
        }
    }

    [Test, Description("Fishing is not foraging, so a Force feeding at sea earns nothing.")]
    public async Task ShouldEarnNothingForFishAsync()
    {
        await AddForagingExperienceTypeAsync();
        await AddForceAsync(unitInstanceId: 1, _OCEAN_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        Assert.That(await ForagingPointsAsync(), Is.Null);
    }

    [Test, Description("A Force in the Player's own Settlement territory is not living off the land, so only the one on unowned ground earns anything.")]
    public async Task ShouldEarnOnlyForTheForceOutsideTheOwnSettlementTerritoryAsync()
    {
        int berriesAssetId = _design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE];

        await AddForagingExperienceTypeAsync();
        await SetOwnershipAsync(_GRASSLAND_TILE_ID, _PLAYER_ID, ownedBySettlementId: 50, occupiedByPlayerId: null);
        await AddSettlementBankAsync(settlementId: 50, Guid.NewGuid(), berriesAssetId, quantity: 50);
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 300);
        await AddForceAsync(unitInstanceId: 2, _OTHER_GRASSLAND_TILE_ID, troops: 100);

        await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion unowned = await ReloadDepletionAsync(_OTHER_GRASSLAND_TILE_ID);

        Assert.That(await ForagingPointsAsync(), Is.EqualTo(unowned.ForageTaken / _RAW_FORAGE_PER_POINT));
    }

    [Test, Description("A database whose experience catalogue was never seeded must not stop a Player ending their Turn, so the Force feeds and the points are dropped.")]
    public async Task ShouldStillFeedTheForceWhenTheExperienceIsRefusedAsync()
    {
        await AddForceAsync(unitInstanceId: 1, _GRASSLAND_TILE_ID, troops: 100);

        string error = await _process.ProcessAsync(EndTurnContext());

        CampaignMapDepletion depletion = await ReloadDepletionAsync(_GRASSLAND_TILE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Empty);
            Assert.That(depletion.ForageTaken, Is.Positive);
            Assert.That(SingleResolvedResult().Shortfall, Is.EqualTo(ScaledAmount.Zero));
        }
    }

    #region Helpers

    private async Task AddForagingExperienceTypeAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.ExperienceTypes.Add(new ExperienceType
        {
            Code = ExperienceTypeCodes.EXTRACTION_FORAGING,
            DisplayName = "Foraging",
            IconPath = "/experience/foraging.png",
            SortOrder = 10
        });

        await context.SaveChangesAsync();
    }

    /// <summary>The foraging points the acting Player has waiting, or null where none were accrued.</summary>
    private async Task<int?> ForagingPointsAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PendingExperienceAccruals
            .Where(row => row.PlayerId == _PLAYER_ID && row.ExperienceType.Code == ExperienceTypeCodes.EXTRACTION_FORAGING)
            .Select(row => (int?)row.Points)
            .SingleOrDefaultAsync();
    }

    /// <summary>
    /// Puts a river of the given width on the tile's own East edge, which is the one edge of it the tile's own row owns outright.
    /// </summary>
    private async Task SetRiverAsync(int tileId, RiverWidth width)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        CampaignMap tile = await context.CampaignMaps.SingleAsync(t => t.CampaignMapId == tileId);
        tile.EastRiver = width;

        await context.SaveChangesAsync();
    }

    private TurnPipelineContextData EndTurnContext() =>
        new(TurnPipelineType.EndCampaignTurn, _GAME_ID, _PLAYER_ID, _CURRENT_ROUND_NUMBER)
        {
            PlayerTurnId = _PLAYER_TURN_ID,
            SharedDbContext = OpenCallersContext()
        };

    private static CampaignMap BuildTile(int tileId, int x, CampaignBiome biome, CampaignGeography geography)
    {
        return new CampaignMap
        {
            CampaignMapId = tileId,
            GameId = _GAME_ID,
            XCoord = x,
            YCoord = 0,
            BiomeTypeId = biome.BiomeTypeId,
            CampaignMapGeographyTypeId = geography.CampaignMapGeographyTypeId,
            Biome = biome,
            Geography = geography,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        };
    }

    /// <summary>Adds a Force, defaulting to the acting Player's own, all healthy, on the campaign map.</summary>
    private async Task AddForceAsync(
        int unitInstanceId,
        int tileId,
        int troops,
        int playerId = _PLAYER_ID,
        int? battleId = null,
        int injured = 0,
        int? unitTemplateId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.Add(TestUnits.WithCommand(new UnitInstance
        {
            Id = unitInstanceId,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapTileId = tileId,
            BattleId = battleId,
            UnitTemplateId = unitTemplateId ?? _design.UnitTemplateId,
            InitialStrength = Math.Max(troops + injured, 1),
            HealthyCount = troops,
            InjuredCount = injured
        }));

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Puts a patch on a tile holding the given whole quantity, yielding one of <paramref name="assetId"/> per unit of it.
    /// </summary>
    private async Task<int> AddBerryPatchAsync(int tileId, long quantity, int? assetId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var category = new MapResourceCategory { Code = "food", DisplayName = "Food" };
        context.MapResourceCategories.Add(category);

        await context.SaveChangesAsync();

        var type = new MapResourceType
        {
            Code = "berries",
            DisplayName = "Berries",
            MapResourceCategoryId = category.Id,
            ExtractionMethod = ExtractionMethod.Gather,
            DiscoveryLikelihood = 1.0m
        };

        context.MapResourceTypes.Add(type);

        await context.SaveChangesAsync();

        context.MapResourceTypeYields.Add(new MapResourceTypeYield
        {
            MapResourceTypeId = type.Id,
            AssetId = assetId ?? _design.AssetIdsByCode[FoodDesignSeed.BERRIES_ASSET_CODE],
            AmountPerUnit = ScaledAmount.FromWhole(1).RawValue,
            IsEnabledByDefault = true
        });

        var instance = new MapResourceInstance
        {
            GameId = _GAME_ID,
            CampaignMapId = tileId,
            MapResourceTypeId = type.Id,
            Slot = MapResourceInstance.MIN_SLOT,
            Quantity = ScaledAmount.FromWhole(quantity).RawValue,
            CreatedOnRound = 1
        };

        context.MapResourceInstances.Add(instance);

        await context.SaveChangesAsync();

        return instance.Id;
    }

    private async Task<long?> PatchQuantityAsync(int instanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.MapResourceInstances.Where(instance => instance.Id == instanceId).Select(instance => instance.Quantity).SingleAsync();
    }

    /// <summary>Adds another design on the shared body and food set, eating the given rations per individual.</summary>
    private async Task<int> AddDesignAsync(long? foodQuantity)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await FoodDesignSeed.AddDesignAsync(context, _design.SupplySetId, _design.BodyComponentId, foodQuantity);
    }

    private async Task AddDepletionAsync(int tileId, long forageTaken, long huntTaken, int fedOnRound)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignMapDepletions.Add(new CampaignMapDepletion
        {
            CampaignMapId = tileId,
            GameId = _GAME_ID,
            ForageTaken = forageTaken,
            HuntTaken = huntTaken,
            FedOnRound = fedOnRound
        });

        await context.SaveChangesAsync();
    }

    /// <summary>Gives the acting Player a flat Hunt modifier in every biome.</summary>
    private async Task AddHuntModifierAsync(long flatWhole)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerYieldModifiers.Add(new PlayerYieldModifier
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            SourceType = ModifierSourceType.Technology,
            SourceId = 10,
            Resource = TileResource.Hunt,
            BiomeTypeId = null,
            FlatValue = ScaledAmount.FromWhole(flatWhole).RawValue,
            PercentValue = 0
        });

        await context.SaveChangesAsync();
    }

    private async Task<CampaignMapDepletion> ReloadDepletionAsync(int tileId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.CampaignMapDepletions.SingleAsync(d => d.CampaignMapId == tileId);
    }

    /// <summary>The results the process handed the underfed resolver on its one call.</summary>
    private IReadOnlyCollection<ForceFeedingResult> ResolvedResults()
    {
        return (IReadOnlyCollection<ForceFeedingResult>)_underfedForceResolver.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IUnderfedForceResolver.ResolveAsync))
            .GetArguments()[5]!;
    }

    private ForceFeedingResult SingleResolvedResult()
    {
        return ResolvedResults().Single();
    }

    /// <summary>Gives a Force a load of the given whole quantities, by Asset id, in a network of its own.</summary>
    private async Task AddUnitBankAsync(int unitInstanceId, IReadOnlyDictionary<int, long> balances, int playerId = _PLAYER_ID)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var bank = new AssetBank
        {
            PlayerId = playerId,
            Kind = AssetBankKind.Unit,
            UnitInstanceId = unitInstanceId,
            NetworkKey = Guid.NewGuid()
        };

        context.AssetBanks.Add(bank);

        await context.SaveChangesAsync();

        context.AssetBankBalances.AddRange(balances.Select(entry => new AssetBankBalance
        {
            AssetBankId = bank.Id,
            AssetId = entry.Key,
            Quantity = ScaledAmount.FromWhole(entry.Value).RawValue
        }));

        await context.SaveChangesAsync();
    }

    private async Task SetForceRationAsync(Ration ration)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerEdicts.Add(new PlayerEdicts { PlayerId = _PLAYER_ID, ForceRation = ration });

        await context.SaveChangesAsync();
    }

    private async Task SetOwnershipAsync(int tileId, int ownedByPlayerId, int? ownedBySettlementId, int? occupiedByPlayerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        CampaignMap tile = await context.CampaignMaps.SingleAsync(t => t.CampaignMapId == tileId);
        tile.OwnedByPlayerId = ownedByPlayerId;
        tile.OwnedBySettlementId = ownedBySettlementId;
        tile.OccupiedByPlayerId = occupiedByPlayerId;

        await context.SaveChangesAsync();
    }

    private async Task AddSettlementBankAsync(int settlementId, Guid networkKey, int assetId, long quantity)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var bank = new AssetBank { PlayerId = _PLAYER_ID, Kind = AssetBankKind.Settlement, SettlementId = settlementId, NetworkKey = networkKey };

        context.AssetBanks.Add(bank);

        await context.SaveChangesAsync();

        context.AssetBankBalances.Add(new AssetBankBalance { AssetBankId = bank.Id, AssetId = assetId, Quantity = ScaledAmount.FromWhole(quantity).RawValue });

        await context.SaveChangesAsync();
    }

    /// <summary>What a Settlement's bank holds of one Asset, raw, or null where the row has gone.</summary>
    private async Task<long?> SettlementQuantityAsync(int settlementId, int assetId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.AssetBankBalances
            .Where(balance => balance.Bank.SettlementId == settlementId && balance.AssetId == assetId)
            .Select(balance => (long?)balance.Quantity)
            .SingleOrDefaultAsync();
    }

    /// <summary>What a Force is still carrying of one Asset, raw, or null where the row has gone.</summary>
    private async Task<long?> CarriedQuantityAsync(int unitInstanceId, int assetId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.AssetBankBalances
            .Where(balance => balance.Bank.UnitInstanceId == unitInstanceId)
            .Where(balance => balance.AssetId == assetId)
            .Select(balance => (long?)balance.Quantity)
            .SingleOrDefaultAsync();
    }

    #endregion
}
