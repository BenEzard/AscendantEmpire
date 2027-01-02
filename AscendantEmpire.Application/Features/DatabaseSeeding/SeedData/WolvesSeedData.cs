using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wolves, the wild ancestor of the dog.
/// </summary>
/// <remarks>
/// Hunted for <see cref="AssetSeedData.CANINE_MEAT"/>, bone, <see cref="AssetSeedData.FURS"/> and hides until DogDomestication moves the pack to Capture (RS-89),
/// which is when it yields the live <see cref="AssetSeedData.DOG"/>. The live Asset is seeded already but no yield names it yet.
/// </remarks>
internal sealed class WolvesSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category wolves are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";

    private const int _CANINE_MEAT_PER_WOLF = 4;
    private const int _BONE_PER_WOLF = 1;
    private const int _FURS_PER_WOLF = 1;
    private const int _HIDES_PER_WOLF = 1;

    /// <summary>
    /// Where wolves range: nearly everywhere in small packs, thinner on the open grassland and thinnest in the dry country.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        Habitat(BiomeType.Forest, CampaignMapGeographyType.Flat, initialMin: 5, initialMax: 15, maximum: 30),
        Habitat(BiomeType.Forest, CampaignMapGeographyType.Hilly, initialMin: 5, initialMax: 15, maximum: 30),
        Habitat(BiomeType.Woodland, CampaignMapGeographyType.Flat, initialMin: 5, initialMax: 15, maximum: 30),
        Habitat(BiomeType.Woodland, CampaignMapGeographyType.Hilly, initialMin: 5, initialMax: 15, maximum: 30),
        Habitat(BiomeType.Tundra, CampaignMapGeographyType.Flat, initialMin: 5, initialMax: 15, maximum: 30),
        Habitat(BiomeType.Tundra, CampaignMapGeographyType.Hilly, initialMin: 5, initialMax: 15, maximum: 30),
        Habitat(BiomeType.Grassland, CampaignMapGeographyType.Flat, initialMin: 4, initialMax: 12, maximum: 25),
        Habitat(BiomeType.Grassland, CampaignMapGeographyType.Hilly, initialMin: 4, initialMax: 12, maximum: 25),
        Habitat(BiomeType.Arid, CampaignMapGeographyType.Flat, initialMin: 3, initialMax: 8, maximum: 15),
        Habitat(BiomeType.Arid, CampaignMapGeographyType.Hilly, initialMin: 3, initialMax: 8, maximum: 15),
        Habitat(BiomeType.Desert, CampaignMapGeographyType.Flat, initialMin: 3, initialMax: 8, maximum: 15),
        Habitat(BiomeType.Desert, CampaignMapGeographyType.Hilly, initialMin: 3, initialMax: 8, maximum: 15)
    ];

    public string Code => "wolves";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.CANINE_MEAT, _BONE_ASSET, AssetSeedData.FURS, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Wolves",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/wolf_40px.png",

            IsRenewable = true,
            IsStratified = false,
            IsDistribution = false,

            IsWaterResource = false,

            ExtractionMethod = ExtractionMethod.Hunt,
            CaptureLikelihood = null,
            RequiresResearchToExtract = true,

            IsLockedUntilTechnology = false,
            IsFoundOnSight = true,
            DiscoveryLikelihood = 1.0m,
            EstimationFuzzyFactorMin = 0.05m,
            EstimationFuzzyFactorMax = 0.20m,

            // A pack hunted out leaves stragglers for three Rounds, with a one-in-five chance each Round that they regroup.
            SurvivalRounds = 3,
            ReseedLikelihood = 0.20m,

            Habitats = [.. _HABITATS],

            Yields =
            [
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[AssetSeedData.CANINE_MEAT],
                    AmountPerUnit = _CANINE_MEAT_PER_WOLF,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_WOLF,
                    IsEnabledByDefault = true
                },

                // Lost until the Furs and HideScrapers technologies switch them on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[AssetSeedData.FURS],
                    AmountPerUnit = _FURS_PER_WOLF,
                    IsEnabledByDefault = false
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_WOLF,
                    IsEnabledByDefault = false
                }
            ]
        };
    }

    private static MapResourceHabitatDto Habitat(BiomeType biome, CampaignMapGeographyType geography, int initialMin, int initialMax, int maximum)
    {
        return new MapResourceHabitatDto
        {
            BiomeType = biome,
            GeographyType = geography,
            InitialQuantityMin = initialMin,
            InitialQuantityMax = initialMax,
            MaximumQuantity = maximum,
            GrowthPercentage = 0.12m,
            SpreadLikelihood = 0.10m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 3
        };
    }
}
