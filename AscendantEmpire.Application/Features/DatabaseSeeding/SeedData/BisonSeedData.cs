using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wild bison, standing for both the bison of the plains and the wisent of the forests.
/// </summary>
/// <remarks>
/// Hunted for <see cref="AssetSeedData.BEEF"/>, bone and hides, and only ever hunted: the bison was never domesticated, so it has no live Asset and no
/// Capture to come.
/// </remarks>
internal sealed class BisonSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category bison are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";

    private const int _BEEF_PER_BISON = 30;
    private const int _BONE_PER_BISON = 3;
    private const int _HIDES_PER_BISON = 2;

    /// <summary>
    /// Where bison range: in great herds on the open grassland, and in smaller bands under the trees.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        Habitat(BiomeType.Grassland, CampaignMapGeographyType.Flat, initialMin: 30, initialMax: 100, maximum: 200, spreadLikelihood: 0.15m, spreadLimitMax: 4),
        Habitat(BiomeType.Grassland, CampaignMapGeographyType.Hilly, initialMin: 20, initialMax: 60, maximum: 120, spreadLikelihood: 0.10m, spreadLimitMax: 3),
        Habitat(BiomeType.Forest, CampaignMapGeographyType.Flat, initialMin: 10, initialMax: 30, maximum: 60, spreadLikelihood: 0.08m, spreadLimitMax: 2),
        Habitat(BiomeType.Forest, CampaignMapGeographyType.Hilly, initialMin: 10, initialMax: 20, maximum: 40, spreadLikelihood: 0.08m, spreadLimitMax: 2)
    ];

    public string Code => "bison";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.BEEF, _BONE_ASSET, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Bison",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/bison_40px.png",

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

            // A herd hunted out leaves stragglers for two Rounds, with a one-in-ten chance each Round that they regroup.
            SurvivalRounds = 2,
            ReseedLikelihood = 0.10m,

            Habitats = [.. _HABITATS],

            Yields =
            [
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[AssetSeedData.BEEF],
                    AmountPerUnit = _BEEF_PER_BISON,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_BISON,
                    IsEnabledByDefault = true
                },

                // Lost until HideScrapers switches it on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_BISON,
                    IsEnabledByDefault = false
                }
            ]
        };
    }

    private static MapResourceHabitatDto Habitat(BiomeType biome, CampaignMapGeographyType geography, int initialMin, int initialMax, int maximum, decimal spreadLikelihood, int spreadLimitMax)
    {
        return new MapResourceHabitatDto
        {
            BiomeType = biome,
            GeographyType = geography,
            InitialQuantityMin = initialMin,
            InitialQuantityMax = initialMax,
            MaximumQuantity = maximum,
            GrowthPercentage = 0.08m,
            SpreadLikelihood = spreadLikelihood,
            SpreadLimitMin = 1,
            SpreadLimitMax = spreadLimitMax
        };
    }
}
