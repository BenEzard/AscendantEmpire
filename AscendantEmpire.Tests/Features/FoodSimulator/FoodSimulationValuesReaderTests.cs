using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Services;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Technologies;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.FoodSimulator;

/// <summary>
/// Tests for <see cref="FoodSimulationValuesReader"/>: that it reads the catalogue as it stands in the database, and says what is missing from it.
/// </summary>
/// <remarks>
/// On the in-memory tier, since every read is a plain LINQ query. The figures seeded here match no seed class, so reading one of those instead would fail.
/// </remarks>
[TestFixture]
internal class FoodSimulationValuesReaderTests : InMemoryTestBase
{
    private const int _FORAGE_ASSET_ID = 1;
    private const int _INFLUENCE_ASSET_ID = 2;
    private const int _STORAGE_CLASS_ID = 5;
    private const int _FOOD_SET_ID = 7;
    private const int _BERRIES_TYPE_ID = 20;
    private const int _COAL_TYPE_ID = 21;

    private readonly FoodSimulationValuesReader _reader = new(
        new SustenanceAssetReader(),
        new MaterialAssetReader(),
        new SupplySetMembershipReader(),
        new MapResourceRegenerationReader());

    [Test, Description("Every figure comes from the live catalogue, so a value edited in the Entity Setup Tool changes the next simulation.")]
    public async Task ShouldReadTheCatalogueAsItStandsAsync()
    {
        await SeedCatalogueAsync();

        FoodSimulationValues values = await ReadAsync();
        FoodSimulationBiome grassland = values.Biomes[BiomeType.Grassland];

        using (Assert.EnterMultipleScope())
        {
            Assert.That((grassland.LabourRequirement, grassland.RegenerationPercent), Is.EqualTo((33, 0.07m)));
            Assert.That(grassland.BaseValues, Is.EquivalentTo(new Dictionary<TileResource, ScaledAmount> { [TileResource.Forage] = ScaledAmount.FromWhole(77) }));
            Assert.That(values.VillageBuildPoints, Is.EqualTo(ScaledAmount.FromWhole(432)));
            Assert.That((values.Settler.Power.RawValue, values.Settler.CampaignMovementPoints.RawValue, values.Settler.Diet.RationsPerPerson.RawValue), Is.EqualTo((1_100, 2_200, 1_300)));
            Assert.That(values.Settler.SpawnSize, Is.EqualTo(87));
            Assert.That(values.CivilianDiet.RationsPerPerson.RawValue, Is.EqualTo(1_400));
            Assert.That(values.CivilianDiet.RationCostByAssetId, Is.EquivalentTo(new Dictionary<int, long> { [_FORAGE_ASSET_ID] = 1_500 }));
        }
    }

    [Test, Description("Only renewable MapResources are read, with their yields and habitats, because the simulation works no other kind.")]
    public async Task ShouldReadOnlyRenewableMapResourcesAsync()
    {
        await SeedCatalogueAsync();

        FoodSimulationValues values = await ReadAsync();

        Assert.That(values.MapResourceTypes.Keys, Is.EqualTo(new[] { _BERRIES_TYPE_ID }));

        FoodSimulationMapResourceType berries = values.MapResourceTypes[_BERRIES_TYPE_ID];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(berries.Yields, Is.EqualTo(new[] { new FoodSimulationYield(_FORAGE_ASSET_ID, 900, IsEnabledByDefault: true) }));
            Assert.That(berries.Habitats.Single().MaximumQuantity, Is.EqualTo(5_000));
        }
    }

    [Test, Description("An Asset no Settlement can bank is left out of the storage classes, which is how the simulation knows not to harvest it.")]
    public async Task ShouldLeaveOutAssetsNoSettlementBanksAsync()
    {
        await SeedCatalogueAsync();

        FoodSimulationValues values = await ReadAsync();

        Assert.That(values.StorageClassIdByBankableAssetId, Is.EquivalentTo(new Dictionary<int, int> { [_FORAGE_ASSET_ID] = _STORAGE_CLASS_ID }));
    }

    [Test, Description("A technology's yield bonuses are its real grants from the live catalogue, and one that grants none is left out so a scenario cannot schedule it.")]
    public async Task ShouldReadTheYieldBonusesEachTechnologyGrantsAsync()
    {
        await SeedCatalogueAsync();

        var grassland = new Technology
        {
            Code = "Grassland",
            DisplayName = "Grassland",
            IconPath = string.Empty,
            Era = TechnologyEra.Stone,
            SortOrder = 1,
            YieldModifierGrants =
            [
                new TechnologyYieldModifierGrant { Resource = TileResource.Forage, BiomeTypeId = BiomeType.Grassland, PercentValue = 170 },
                new TechnologyYieldModifierGrant { Resource = TileResource.Wood, FlatValue = 3_000 }
            ],
            MapResourceYieldGrants = [new TechnologyMapResourceYieldGrant { MapResourceTypeId = _BERRIES_TYPE_ID, CampaignMapGeographyTypeId = CampaignMapGeographyType.Hilly, MaximumBonus = 100 }]
        };

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Technologies.AddRange(grassland, new Technology { Code = "Pottery", DisplayName = "Pottery", IconPath = string.Empty, Era = TechnologyEra.Stone, SortOrder = 2 });
            await context.SaveChangesAsync();
        }

        FoodSimulationValues values = await ReadAsync();

        Assert.That(values.YieldModifiersByTechnologyId.Keys, Is.EqualTo(new[] { grassland.Id }));
        Assert.That(values.YieldModifiersByTechnologyId[grassland.Id], Is.EquivalentTo(new[]
        {
            new YieldModifier(TileResource.Forage, BiomeType.Grassland, FlatValue: 0, PercentValue: 170),
            new YieldModifier(TileResource.Wood, Biome: null, FlatValue: 3_000, PercentValue: 0)
        }));
        Assert.That(values.PatchYieldBonusesByTechnologyId.Keys, Is.EqualTo(new[] { grassland.Id }));
        Assert.That(
            values.PatchYieldBonusesByTechnologyId[grassland.Id],
            Is.EqualTo(new[] { new PatchYieldBonus(_BERRIES_TYPE_ID, Biome: null, CampaignMapGeographyType.Hilly, MaximumBonus: 100) }));
    }

    [Test, Description("An unseeded database is refused naming everything missing at once, rather than failing part-way through a simulation.")]
    public async Task ShouldNameEverythingMissingFromTheCatalogueAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<FoodSimulationValues> result = await _reader.GetValuesAsync(context);

        string errors = string.Join("; ", result.Errors);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(errors, Does.Contain(GameSetupService.SETTLER_TEMPLATE_CODE));
            Assert.That(errors, Does.Contain(StructureSeedData.VILLAGE_CODE));
            Assert.That(errors, Does.Contain("Food requirement"));
            Assert.That(errors, Does.Contain("Biomes"));
            Assert.That(errors, Does.Contain("Forage"));
        }
    }

    private async Task<FoodSimulationValues> ReadAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<FoodSimulationValues> result = await _reader.GetValuesAsync(context);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    private async Task SeedCatalogueAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignBiomes.Add(new CampaignBiome
        {
            BiomeTypeId = BiomeType.Grassland,
            Name = "Grassland",
            MapEditorHtmlColor = "#90ee90",
            LabourRequirement = 33,
            RegenerationPercent = 0.07m,
            BaseForageValue = 77_000
        });

        context.Assets.AddRange(
            BuildAsset(_FORAGE_ASSET_ID, SustenanceResourceAssets.CodesByResource[SustenanceResource.Forage], AssetStorageScope.SettlementBank),
            BuildAsset(_INFLUENCE_ASSET_ID, "Test.Influence", AssetStorageScope.Player));

        context.SupplySets.Add(new SupplySet
        {
            Id = _FOOD_SET_ID,
            Code = SupplySetSeedData.HUMAN_FOOD,
            DisplayName = "Human Food",
            SupplyType = SupplyType.Food,
            Assets = [new SupplySetAsset { AssetId = _FORAGE_ASSET_ID, AmountPerUnit = 1_500 }]
        });

        var body = new UnitComponent { Code = UnitComponentSeedData.HUMAN_BODY_CODE, DisplayName = "Human", ComponentType = ComponentType.Body };

        context.UnitComponentSupplyRequirements.Add(new UnitComponentSupplyRequirement { UnitComponent = body, SupplySetId = _FOOD_SET_ID, Quantity = 1_400 });

        context.UnitTemplates.Add(new UnitTemplate
        {
            Code = GameSetupService.SETTLER_TEMPLATE_CODE,
            DisplayName = "Settler",
            MapImagePath = "settler.png",
            BodyComponent = body,
            Compiled = new CompiledUnitTemplate
            {
                DisplayName = "Settler",
                MapImagePath = "settler.png",
                Power = 1_100,
                CampaignMovementPoints = 2_200,
                FoodSupplySetId = _FOOD_SET_ID,
                FoodQuantity = 1_300,
                OrganisationTag = new Tag { Code = "settlers", DisplayName = "Settlers", TagType = TagType.MilitaryOrganisationalGroup, UnledDefaultSize = 87 }
            }
        });

        context.Structures.Add(new Structure
        {
            Code = StructureSeedData.VILLAGE_CODE,
            Name = "Village",
            RequiresSlotType = TileSlotType.Primary,
            AllowedPositions = PositionOnTile.WholeTile,
            CanBeBuiltOnCampaignMap = true,
            CanBeBuiltOnBattleMap = false,
            DualMapBuildTrigger = false,
            BuildPointsRequired = 432_000,
            SightRange = 2,
            SightDirection = DetectionDirection.FullRadius,
            Asserts = StructureAssertion.Owned,
            MapImagePath = "village.png",
            FullImagePath = "village.png"
        });

        context.MapResourceTypes.AddRange(
            new MapResourceType
            {
                Id = _BERRIES_TYPE_ID,
                Code = "berries",
                DisplayName = "Berries",
                IsRenewable = true,
                ExtractionMethod = ExtractionMethod.Gather,
                Yields = [new MapResourceTypeYield { AssetId = _FORAGE_ASSET_ID, AmountPerUnit = 900, IsEnabledByDefault = true }],
                Habitats = [new MapResourceHabitat { BiomeTypeId = BiomeType.Grassland, MaximumQuantity = 5_000, GrowthPercentage = 0.1m }]
            },
            new MapResourceType { Id = _COAL_TYPE_ID, Code = "coal", DisplayName = "Coal", IsStratified = true, ExtractionMethod = ExtractionMethod.Mine });

        await context.SaveChangesAsync();
    }

    private static Asset BuildAsset(int id, string code, AssetStorageScope storageScope)
    {
        return new Asset
        {
            Id = id,
            Code = code,
            DisplayName = code,
            IconPath = "test.png",
            IsGradedAsset = false,
            SortOrder = id,
            StorageScope = storageScope,
            StorageClassId = _STORAGE_CLASS_ID
        };
    }
}
