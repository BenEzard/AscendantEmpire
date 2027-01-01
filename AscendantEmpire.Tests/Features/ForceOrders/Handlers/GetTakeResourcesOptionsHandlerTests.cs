using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Maps.TileAssets.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.ForceOrders.TakeResources;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="GetTakeResourcesOptionsHandler"/> — what the take-resources dialog opens with.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The handler reads through <see cref="ForceActionContextBuilder"/>, which projects only scalar columns off
/// <see cref="CompiledUnitTemplate"/> and never its <c>Attack</c>/<c>Resistance</c> complex types, and the handler itself writes nothing and opens no
/// transaction — so per <c>docs/testing.md</c> this is the lightest tier that suffices.
/// </para>
/// <para>
/// Every Force here is built from one template on one tile, and every patch is authored with no fuzzy range unless a case is about estimates — so a
/// quantity reads as itself and a test about the pooling is not also a test about the error. The capacity figures are derived from the template's own
/// Carrying Capacity rather than written out.
/// </para>
/// </remarks>
[TestFixture]
internal class GetTakeResourcesOptionsHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const long _GAME_SEED = 987_654_321;
    private const int _PLAYER_ID = 1;
    private const int _OTHER_PLAYER_ID = 2;
    private const int _TILE_ID = 112;
    private const int _OTHER_TILE_ID = 113;
    private const int _TEMPLATE_ID = 1;
    private const int _TAG_ID = 9;
    private const long _CAMPAIGN_MOVEMENT_POINTS = 1_000;

    private const int _OWN_VILLAGE_ID = 31;
    private const int _OWN_UNFINISHED_VILLAGE_ID = 32;
    private const int _OTHER_PLAYERS_VILLAGE_ID = 33;

    /// <summary>1.0 of the Asset per unit of the MapResource, so what the tile offers reads as the quantity itself.</summary>
    private const long _ONE_PER_UNIT = 1_000;

    /// <summary>A foodstuff's weight, which is one by the calibration every other weight is priced against.</summary>
    private const long _FOODSTUFF_WEIGHT = 1_000;

    /// <summary>The template's per-individual Carrying Capacity: three Turns' food, as the seeded body grants.</summary>
    private const long _CARRYING_CAPACITY_PER_INDIVIDUAL = 3_000;

    private GetTakeResourcesOptionsHandler _handler = null!;

    private int _berriesAssetId;
    private int _hidesAssetId;

    [SetUp]
    public async Task SetUpAsync()
    {
        _handler = new GetTakeResourcesOptionsHandler(
            NullLogger<GetTakeResourcesOptionsHandler>.Instance,
            DbFactory,
            new ForceActionContextBuilder(
                DbFactory,
                new TakeableMapResourceReader(NullLogger<TakeableMapResourceReader>.Instance),
                new ForceCarryingCapacityReader(new PlayerCarryingCapacityReader()),
                new TileAssetReader(),
                new SpottedForceReader(),
                new PlayerRelationshipReader(),
                Substitute.For<IContactReachReader>(),
                Substitute.For<IMediator>()),
            new ForceCargoReader(),
            new TileAssetDropService(NullLogger<TileAssetDropService>.Instance, Substitute.For<IAssetBankCreditService>()));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Tags.Add(new Tag
        {
            Id = _TAG_ID,
            Code = OrganisationTagCodes.SETTLER,
            DisplayName = "Settler",
            TagType = TagType.MilitaryOrganisationalGroup,
            LeadershipModel = LeadershipModel.Unled,
            UnledBaseSize = 25,
            UnledDefaultSize = 100,
            UnledMaxSize = 200
        });

        AddGame(context);
        AddTemplate(context);
        AddTiles(context);

        await context.SaveChangesAsync();

        _berriesAssetId = await AddAssetAsync(context, "Foodstuffs.PlantFoods.Berries", "Berries");
        _hidesAssetId = await AddAssetAsync(context, "RawMaterials.RawMaterials.Hides", "Hides");
    }

    [Test, Description("The ordinary case: the tile's Asset is offered with everything the dialog needs to draw it and to price a drag against it.")]
    public async Task ShouldOfferTheTilesAssetWithItsPresentationAndWeightAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddPatchAsync(context, "berries", "Berry Patch", quantityWhole: 240, [(_berriesAssetId, _ONE_PER_UNIT)]);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        TakeResourcesTileAsset asset = result.SuccessValue!.TileAssets.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(asset.AssetId, Is.EqualTo(_berriesAssetId));
            Assert.That(asset.AssetDisplayName, Is.EqualTo("Berries"));
            Assert.That(asset.IconPath, Is.EqualTo("/icon.png"), "The Asset's own icon, not the MapResourceType's tile artwork.");
            Assert.That(asset.Quantity, Is.EqualTo(240), "At 1.0 per unit the Asset on offer is the quantity itself.");
            Assert.That(asset.CarryingWeight, Is.EqualTo(1m));
            Assert.That(asset.IsEstimate, Is.False, "This type carries no fuzzy range, so there is nothing to fuzz.");
        }
    }

    [Test, Description("A pile is goods already gathered and counted, so it is offered at its true quantity and not as an estimate.")]
    public async Task ShouldOfferAPileExactlyAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddPileAsync(context, _berriesAssetId, quantityWhole: 12);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        TakeResourcesTileAsset asset = result.SuccessValue!.TileAssets.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(asset.AssetId, Is.EqualTo(_berriesAssetId));
            Assert.That(asset.AssetDisplayName, Is.EqualTo("Berries"));
            Assert.That(asset.Quantity, Is.EqualTo(12));
            Assert.That(asset.CarryingWeight, Is.EqualTo(1m));
            Assert.That(asset.IsEstimate, Is.False);
        }
    }

    [Test, Description("A pile and an estimated patch of the same Asset are one line to the player, and the line is an estimate because part of it is.")]
    public async Task ShouldPoolAPileWithAnEstimatedPatchOfTheSameAssetAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddPatchAsync(context, "berries", "Berry Patch", quantityWhole: 100, [(_berriesAssetId, _ONE_PER_UNIT)], estimationFuzzyFactor: 0.5m);
            await AddPileAsync(context, _berriesAssetId, quantityWhole: 1_000);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        TakeResourcesTileAsset asset = result.SuccessValue!.TileAssets.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(asset.IsEstimate, Is.True);
            Assert.That(asset.Quantity, Is.InRange(1_050, 1_150), "The whole pile plus the patch's estimate, which is half either way of a hundred.");
        }
    }

    [Test, Description("A yield's rate is what turns a quantity of a patch into an Asset, so a patch giving two per unit offers twice its quantity.")]
    public async Task ShouldOfferTheAssetAtTheYieldsRateAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddPatchAsync(context, "deer", "Deer Herd", quantityWhole: 10, [(_hidesAssetId, 2 * _ONE_PER_UNIT)]);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        Assert.That(result.SuccessValue!.TileAssets.Single().Quantity, Is.EqualTo(20));
    }

    [Test, Description("Two patches of the same thing are one pile to the player, so their Assets are pooled rather than listed per patch.")]
    public async Task ShouldPoolOneAssetAcrossBothOfATilesPatchesAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddPatchAsync(context, "berries", "Berry Patch", quantityWhole: 30, [(_berriesAssetId, _ONE_PER_UNIT)]);
            await AddPatchAsync(context, "brambles", "Brambles", quantityWhole: 20, [(_berriesAssetId, _ONE_PER_UNIT)], slot: MapResourceInstance.MAX_SLOT);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        Assert.That(result.SuccessValue!.TileAssets.Single().Quantity, Is.EqualTo(50));
    }

    [Test, Description("A patch giving several Assets offers each of them, in ascending Asset id, since the dialog moves them independently.")]
    public async Task ShouldOfferEveryAssetAPatchGivesAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddPatchAsync(context, "deer", "Deer Herd", quantityWhole: 10, [(_berriesAssetId, _ONE_PER_UNIT), (_hidesAssetId, _ONE_PER_UNIT)]);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        Assert.That(
            result.SuccessValue!.TileAssets.Select(asset => asset.AssetId),
            Is.EqualTo(new[] { _berriesAssetId, _hidesAssetId }.Order()).AsCollection);
    }

    [Test, Description("A player sees their own fuzzed figure rather than the truth, and is told it is one, so a plan built on it can be short without being a bug.")]
    public async Task ShouldFuzzAQuantityWhoseTypeCarriesARangeAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddPatchAsync(context, "berries", "Berry Patch", quantityWhole: 100, [(_berriesAssetId, _ONE_PER_UNIT)], estimationFuzzyFactor: 0.5m);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        TakeResourcesTileAsset asset = result.SuccessValue!.TileAssets.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(asset.IsEstimate, Is.True);
            Assert.That(asset.Quantity, Is.InRange(50, 150), "Half either way of a hundred, which is the range the factor allows.");
        }
    }

    [Test, Description("An Asset nothing could carry away is not offered at all, the same judgement the reader makes about a yield that is switched off.")]
    public async Task ShouldNotOfferAnAssetThatCannotBeCarriedAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            int veterancyAssetId = await AddAssetAsync(context, "Experience.Experience.Veterancy", "Veterancy", carryingWeight: null);

            await AddPatchAsync(context, "berries", "Berry Patch", quantityWhole: 30, [(_berriesAssetId, _ONE_PER_UNIT)]);
            await AddPatchAsync(context, "stones", "Standing Stones", quantityWhole: 30, [(veterancyAssetId, _ONE_PER_UNIT)], slot: MapResourceInstance.MAX_SLOT);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        Assert.That(result.SuccessValue!.TileAssets.Select(asset => asset.AssetId), Is.EqualTo(new[] { _berriesAssetId }).AsCollection);
    }

    [Test, Description("A bare tile succeeds with nothing on offer, so the dialog says there is nothing here rather than showing an error.")]
    public async Task ShouldSucceedWithNoAssetsOnABareTileAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue!.TileAssets, Is.Empty);
            Assert.That(result.SuccessValue!.Forces, Has.Exactly(1).Items, "The Forces are still described: the dialog also redistributes what they hold.");
        }
    }

    [Test, Description("The capacity the player drags against is the budget the order is judged by, so it comes off the design rather than from any client-side rate.")]
    public async Task ShouldDescribeAForcesCapacityAndStrengthAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddPatchAsync(context, "berries", "Berry Patch", quantityWhole: 30, [(_berriesAssetId, _ONE_PER_UNIT)]);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10, injuredCount: 3);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        TakeResourcesForceState force = result.SuccessValue!.Forces.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(force.UnitInstanceId, Is.EqualTo(5));
            Assert.That(force.DisplayName, Is.EqualTo("Settler"), "The compiled template's name, since this Force was never named.");
            Assert.That(force.UnitTemplateId, Is.EqualTo(_TEMPLATE_ID));
            Assert.That(force.HealthyCount, Is.EqualTo(10));
            Assert.That(force.InjuredCount, Is.EqualTo(3));
            Assert.That(force.InitialStrength, Is.EqualTo(13));
            Assert.That(force.CarryingCapacity, Is.EqualTo(CapacityFor(10)), "The wounded carry nothing, so only the healthy are counted.");
            Assert.That(force.Carrying, Is.Empty);
        }
    }

    [Test, Description("Picking up costs a whole turn, so the share still unspent is derived on the server rather than left to the client to work out.")]
    [TestCase(1_000L, 1.0, Description = "An unmoved Force.")]
    [TestCase(500L, 0.5, Description = "Half a turn spent.")]
    [TestCase(0L, 0.0, Description = "Nothing left.")]
    [TestCase(1_500L, 1.0, Description = "Movement carried in from last turn, which must not read as more than a whole turn.")]
    public async Task ShouldReportTheShareOfTheTurnStillUnspentAsync(long movementRemaining, decimal expectedTurnRemaining)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10, campaignMovementRemaining: movementRemaining);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        Assert.That(result.SuccessValue!.Forces.Single().TurnRemaining, Is.EqualTo(expectedTurnRemaining));
    }

    [Test, Description("What a Force is already carrying is what the dialog subtracts from its capacity, so each stack arrives with its own weight and artwork.")]
    public async Task ShouldDescribeWhatAForceIsAlreadyCarryingAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
            await AddHoldAsync(context, forceId: 5, [(_berriesAssetId, 12)]);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        TakeResourcesAssetStack stack = result.SuccessValue!.Forces.Single().Carrying.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stack.AssetId, Is.EqualTo(_berriesAssetId));
            Assert.That(stack.AssetDisplayName, Is.EqualTo("Berries"));
            Assert.That(stack.IconPath, Is.EqualTo("/icon.png"));
            Assert.That(stack.Quantity, Is.EqualTo(12));
            Assert.That(stack.CarryingWeight, Is.EqualTo(1m));
        }
    }

    [Test, Description("A short patch is divided in ascending Force id, so the dialog lists the Forces in the order the order itself will serve them.")]
    public async Task ShouldListForcesInAscendingIdAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddForceAsync(context, unitInstanceId: 9, healthyCount: 10);
            await AddForceAsync(context, unitInstanceId: 4, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([9, 4]);

        Assert.That(result.SuccessValue!.Forces.Select(force => force.UnitInstanceId), Is.EqualTo(new[] { 4, 9 }).AsCollection);
    }

    [Test, Description("The dialog labels its drop target Deposit or Drop by this flag, so it must follow the drop service's own test for a store that takes a drop.")]
    [TestCase(null, false, Description = "Unowned land: a drop lies on the ground.")]
    [TestCase(_OWN_VILLAGE_ID, true, Description = "The player's own finished settlement takes the drop into its store.")]
    [TestCase(_OWN_UNFINISHED_VILLAGE_ID, false, Description = "A settlement still being built has no store.")]
    [TestCase(_OTHER_PLAYERS_VILLAGE_ID, false, Description = "Another player's territory is not the dropper's store.")]
    public async Task ShouldSayWhetherADropGoesIntoASettlementAsync(int? ownedBySettlementId, bool expected)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddSettlementsAsync(context);

            CampaignMap tile = await context.CampaignMaps.SingleAsync(row => row.CampaignMapId == _TILE_ID);
            tile.OwnedBySettlementId = ownedBySettlementId;
            await context.SaveChangesAsync();

            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5]);

        Assert.That(result.SuccessValue!.DropsIntoSettlement, Is.EqualTo(expected));
    }

    [Test, Description("Another player's Force is refused exactly as a missing one, or the response would let ids be probed for what a rival is fielding.")]
    public async Task ShouldRefuseAnotherPlayersForceAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddPatchAsync(context, "berries", "Berry Patch", quantityWhole: 30, [(_berriesAssetId, _ONE_PER_UNIT)]);
            await AddForceAsync(context, unitInstanceId: 8, playerId: _OTHER_PLAYER_ID, healthyCount: 10);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([8]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
        }
    }

    [Test, Description("A Force id that matches nothing is not found, which is what stops the dialog opening on a Force that has since been wiped out.")]
    public async Task ShouldRefuseAForceThatDoesNotExistAsync()
    {
        ServiceResult<TakeResourcesOptions> result = await HandleAsync([999]);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("One pile cannot be assembled from two tiles, so a selection spanning them is refused rather than having a tile picked for it.")]
    public async Task ShouldRefuseASelectionSpanningTwoTilesAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            await AddPatchAsync(context, "berries", "Berry Patch", quantityWhole: 30, [(_berriesAssetId, _ONE_PER_UNIT)]);
            await AddForceAsync(context, unitInstanceId: 5, healthyCount: 10);
            await AddForceAsync(context, unitInstanceId: 6, healthyCount: 10, campaignMapTileId: _OTHER_TILE_ID);
        }

        ServiceResult<TakeResourcesOptions> result = await HandleAsync([5, 6]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("not all on the same tile"));
        }
    }

    [Test, Description("An empty selection is a malformed request, caught by validation rather than reaching the builder as a selection of nothing.")]
    public async Task ShouldRefuseAnEmptySelectionAsync()
    {
        ServiceResult<TakeResourcesOptions> result = await HandleAsync([]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("At least one Force Id is required."));
        }
    }

    /// <summary>
    /// The weight a Force of this many healthy individuals can carry.
    /// </summary>
    /// <remarks>
    /// Derived from the design figure rather than written out, so re-pricing the fixture's template cannot falsify every capacity here.
    /// </remarks>
    private static decimal CapacityFor(int healthyCount)
    {
        return ScaledAmount.FromRaw(_CARRYING_CAPACITY_PER_INDIVIDUAL * healthyCount).ToDecimal();
    }

    private async Task<ServiceResult<TakeResourcesOptions>> HandleAsync(int[] forceIds, int playerId = _PLAYER_ID)
    {
        return await _handler.Handle(new GetTakeResourcesOptionsRequest(_GAME_ID, playerId, forceIds), CancellationToken.None);
    }

    /// <summary>Adds the game, whose generation seed is what every estimate is derived from.</summary>
    private static void AddGame(AscendantEmpireContext context)
    {
        context.GameIndex.Add(new GameIndex
        {
            Id = _GAME_ID,
            CampaignMapIndexId = 1,
            GameName = "Take Resources Game",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = _GAME_SEED,
            BattleMapSize = 50
        });
    }

    /// <summary>Adds the one template every Force here is built from, plus the compiled snapshot every runtime read goes through.</summary>
    private static void AddTemplate(AscendantEmpireContext context)
    {
        context.UnitTemplates.Add(new UnitTemplate
        {
            Id = _TEMPLATE_ID,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = 1
        });

        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = _TEMPLATE_ID,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponentId = 1,
            CampaignMovementPoints = _CAMPAIGN_MOVEMENT_POINTS,
            CarryingCapacity = _CARRYING_CAPACITY_PER_INDIVIDUAL,
            OrganisationTagId = _TAG_ID,
            Capabilities = []
        });
    }

    /// <summary>
    /// Adds the two tiles the Forces stand on, plus the biome and geography they draw on.
    /// </summary>
    /// <remarks>
    /// Real tiles are needed because the context builder projects the tile's water flag and geography off the Force's <c>CampaignMap</c> navigation.
    /// </remarks>
    private static void AddTiles(AscendantEmpireContext context)
    {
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
            MapEditorHtmlColor = "#7cb342"
        };

        context.CampaignGeographies.Add(flat);
        context.CampaignBiomes.Add(grassland);

        AddTile(_TILE_ID, xCoord: 1);
        AddTile(_OTHER_TILE_ID, xCoord: 2);

        void AddTile(int tileId, int xCoord)
        {
            context.CampaignMaps.Add(new CampaignMap
            {
                CampaignMapId = tileId,
                GameId = _GAME_ID,
                XCoord = xCoord,
                YCoord = 1,
                BiomeTypeId = grassland.BiomeTypeId,
                CampaignMapGeographyTypeId = flat.CampaignMapGeographyTypeId,
                Biome = grassland,
                Geography = flat,
                Game = null!,
                FirstVisitor = null,
                LastVisitor = null,
                OwnedBy = null
            });
        }
    }

    /// <summary>Adds a Force, defaulting to the player's own unmoved settler on the shared tile.</summary>
    private static async Task AddForceAsync(
        AscendantEmpireContext context,
        int unitInstanceId,
        int healthyCount,
        int playerId = _PLAYER_ID,
        int injuredCount = 0,
        int campaignMapTileId = _TILE_ID,
        long campaignMovementRemaining = _CAMPAIGN_MOVEMENT_POINTS)
    {
        context.UnitInstances.Add(TestUnits.WithCommand(new UnitInstance
        {
            Id = unitInstanceId,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapTileId = campaignMapTileId,
            UnitTemplateId = _TEMPLATE_ID,
            InitialStrength = healthyCount + injuredCount,
            HealthyCount = healthyCount,
            InjuredCount = injuredCount,
            CampaignMovementRemaining = campaignMovementRemaining
        }));

        await context.SaveChangesAsync();
    }

    /// <summary>Gives a Force a hold already carrying Assets, so the dialog has something to redistribute.</summary>
    private static async Task AddHoldAsync(AscendantEmpireContext context, int forceId, IReadOnlyCollection<(int AssetId, int QuantityWhole)> stacks)
    {
        var bank = new AssetBank
        {
            PlayerId = _PLAYER_ID,
            Kind = AssetBankKind.Unit,
            UnitInstanceId = forceId
        };

        context.AssetBanks.Add(bank);
        await context.SaveChangesAsync();

        context.AssetBankBalances.AddRange(stacks.Select(stack => new AssetBankBalance
        {
            AssetBankId = bank.Id,
            AssetId = stack.AssetId,
            Quantity = ScaledAmount.FromWhole(stack.QuantityWhole).RawValue
        }));

        await context.SaveChangesAsync();
    }

    /// <summary>An Asset in the catalogue, bankable and carriable, so a yield pointed at it survives the reader.</summary>
    private static async Task<int> AddAssetAsync(AscendantEmpireContext context, string code, string displayName, long? carryingWeight = _FOODSTUFF_WEIGHT)
    {
        var storageClass = new StorageClass { Code = $"{code}-store", DisplayName = "Store" };
        context.StorageClasses.Add(storageClass);

        var metaCategory = new AssetMetaCategory { Code = $"{code}-meta", DisplayName = "Meta", SortOrder = 1, IconPath = "/icon.png" };
        context.AssetMetaCategories.Add(metaCategory);

        await context.SaveChangesAsync();

        var asset = new Asset
        {
            Code = code,
            DisplayName = displayName,
            IconPath = "/icon.png",
            IsGradedAsset = false,
            SortOrder = 1,
            AssetMetaCategoryId = metaCategory.Id,
            StorageClassId = storageClass.Id,
            CarryingWeight = carryingWeight
        };

        context.Assets.Add(asset);
        await context.SaveChangesAsync();

        return asset.Id;
    }

    /// <summary>The player's own finished and unfinished settlements and a rival's finished one, any of which a test can make the shared tile's owner.</summary>
    private static async Task AddSettlementsAsync(AscendantEmpireContext context)
    {
        context.StructureInstances.AddRange(
            BuildStructure(id: 101, _PLAYER_ID, completedOnTurnId: 2),
            BuildStructure(id: 102, _PLAYER_ID, completedOnTurnId: null),
            BuildStructure(id: 103, _OTHER_PLAYER_ID, completedOnTurnId: 2));

        context.Settlements.AddRange(
            BuildSettlement(_OWN_VILLAGE_ID, structureInstanceId: 101, _PLAYER_ID),
            BuildSettlement(_OWN_UNFINISHED_VILLAGE_ID, structureInstanceId: 102, _PLAYER_ID),
            BuildSettlement(_OTHER_PLAYERS_VILLAGE_ID, structureInstanceId: 103, _OTHER_PLAYER_ID));

        await context.SaveChangesAsync();

        static StructureInstance BuildStructure(int id, int ownedByPlayerId, int? completedOnTurnId)
        {
            return new StructureInstance
            {
                Id = id,
                GameId = _GAME_ID,
                CampaignMapTileId = _TILE_ID,
                StructureId = 1,
                SlotType = TileSlotType.Primary,
                OwnedByPlayerId = ownedByPlayerId,
                CreatedOnTurnId = 1,
                CompletedOnTurnId = completedOnTurnId
            };
        }

        static Settlement BuildSettlement(int id, int structureInstanceId, int foundingPlayerId)
        {
            return new Settlement
            {
                Id = id,
                GameId = _GAME_ID,
                StructureInstanceId = structureInstanceId,
                FoundingPlayerId = foundingPlayerId,
                Tier = SettlementTier.Village,
                FoundedOnRoundNumber = 1,
                FoundedOnTurnId = 1
            };
        }
    }

    /// <summary>A pile lying on the shared tile.</summary>
    private static async Task AddPileAsync(AscendantEmpireContext context, int assetId, int quantityWhole)
    {
        context.TileAssets.Add(new TileAsset { GameId = _GAME_ID, CampaignMapId = _TILE_ID, AssetId = assetId, Quantity = ScaledAmount.FromWhole(quantityWhole).RawValue, DroppedOnRound = 1 });

        await context.SaveChangesAsync();
    }

    /// <summary>A discovered MapResource on the shared tile, with its type and yields behind it.</summary>
    private static async Task AddPatchAsync(
        AscendantEmpireContext context,
        string code,
        string displayName,
        int quantityWhole,
        IReadOnlyCollection<(int AssetId, long AmountPerUnit)> yields,
        string? iconPath = null,
        byte slot = MapResourceInstance.MIN_SLOT,
        decimal? estimationFuzzyFactor = null)
    {
        var category = new MapResourceCategory { Code = $"{code}-category", DisplayName = "Category", SortOrder = 1 };
        context.MapResourceCategories.Add(category);

        await context.SaveChangesAsync();

        var type = new MapResourceType
        {
            Code = code,
            DisplayName = displayName,
            MapResourceCategoryId = category.Id,
            SortOrder = 1,
            IconPath = iconPath,
            ExtractionMethod = ExtractionMethod.Gather,
            DiscoveryLikelihood = 1m
        };

        context.MapResourceTypes.Add(type);
        await context.SaveChangesAsync();

        context.MapResourceTypeYields.AddRange(yields.Select(yield => new MapResourceTypeYield
        {
            MapResourceTypeId = type.Id,
            AssetId = yield.AssetId,
            AmountPerUnit = yield.AmountPerUnit,
            IsEnabledByDefault = true
        }));

        var instance = new MapResourceInstance
        {
            GameId = _GAME_ID,
            CampaignMapId = _TILE_ID,
            MapResourceTypeId = type.Id,
            Slot = slot,
            Quantity = ScaledAmount.FromWhole(quantityWhole).RawValue,
            EstimationFuzzyFactor = estimationFuzzyFactor,
            CreatedOnRound = 1
        };

        context.MapResourceInstances.Add(instance);
        await context.SaveChangesAsync();

        context.PlayerKnownMapResources.Add(new PlayerKnownMapResource
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            MapResourceInstanceId = instance.Id,
            DiscoveredOnRound = 1
        });

        await context.SaveChangesAsync();
    }
}
