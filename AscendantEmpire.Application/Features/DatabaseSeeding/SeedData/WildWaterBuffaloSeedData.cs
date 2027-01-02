using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wild water buffalo, the wild form of the draught animal of the rice paddies.
/// </summary>
/// <remarks>
/// Hunted for <see cref="AssetSeedData.BEEF"/>, bone and hides until a domestication technology moves the herd to Capture (RS-89), which is when it yields the live
/// <see cref="AssetSeedData.WATER_BUFFALO"/>. The live Asset is seeded already but no yield names it yet.
/// </remarks>
internal sealed class WildWaterBuffaloSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category water buffalo are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";

    private const int _BEEF_PER_BUFFALO = 30;
    private const int _BONE_PER_BUFFALO = 3;
    private const int _HIDES_PER_BUFFALO = 2;

    /// <summary>
    /// Where water buffalo wallow: on low, wet ground only, thickest in the jungle and thinner on the grassland.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        Habitat(BiomeType.Jungle, initialMin: 10, initialMax: 40, maximum: 80),
        Habitat(BiomeType.Grassland, initialMin: 10, initialMax: 30, maximum: 60)
    ];

    public string Code => "wild-water-buffalo";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.BEEF, _BONE_ASSET, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Wild Water Buffalo",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/water-buffalo_40px.png",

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
                    AmountPerUnit = _BEEF_PER_BUFFALO,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_BUFFALO,
                    IsEnabledByDefault = true
                },

                // Lost until HideScrapers switches it on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_BUFFALO,
                    IsEnabledByDefault = false
                }
            ]
        };
    }

    private static MapResourceHabitatDto Habitat(BiomeType biome, int initialMin, int initialMax, int maximum)
    {
        return new MapResourceHabitatDto
        {
            BiomeType = biome,
            GeographyType = CampaignMapGeographyType.Flat,
            InitialQuantityMin = initialMin,
            InitialQuantityMax = initialMax,
            MaximumQuantity = maximum,
            GrowthPercentage = 0.08m,
            SpreadLikelihood = 0.10m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 3
        };
    }
}
