using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wild reindeer, the wild form of the herded reindeer of the far north.
/// </summary>
/// <remarks>
/// Hunted for <see cref="AssetSeedData.VENISON"/>, bone, <see cref="AssetSeedData.ANTLER"/> and hides until a herding technology moves the herd to Capture (RS-89),
/// which is when it yields the live <see cref="AssetSeedData.REINDEER"/>. The live Asset is seeded already but no yield names it yet.
/// </remarks>
internal sealed class WildReindeerSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category reindeer are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";

    private const int _VENISON_PER_REINDEER = 10;
    private const int _BONE_PER_REINDEER = 1;
    private const int _ANTLER_PER_REINDEER = 1;
    private const int _HIDES_PER_REINDEER = 1;

    /// <summary>
    /// Where reindeer roam: the tundra alone, in great herds on the plains and smaller ones on the hills, spreading far as they migrate.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        Habitat(CampaignMapGeographyType.Flat, initialMin: 40, initialMax: 120, maximum: 250),
        Habitat(CampaignMapGeographyType.Hilly, initialMin: 20, initialMax: 60, maximum: 120)
    ];

    public string Code => "wild-reindeer";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.VENISON, _BONE_ASSET, AssetSeedData.ANTLER, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Wild Reindeer",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/reindeer_40px.png",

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

            // A herd hunted out leaves stragglers for two Rounds, with a 15% chance each Round that they regroup.
            SurvivalRounds = 2,
            ReseedLikelihood = 0.15m,

            Habitats = [.. _HABITATS],

            Yields =
            [
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[AssetSeedData.VENISON],
                    AmountPerUnit = _VENISON_PER_REINDEER,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_REINDEER,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[AssetSeedData.ANTLER],
                    AmountPerUnit = _ANTLER_PER_REINDEER,
                    IsEnabledByDefault = true
                },

                // Lost until HideScrapers switches it on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_REINDEER,
                    IsEnabledByDefault = false
                }
            ]
        };
    }

    private static MapResourceHabitatDto Habitat(CampaignMapGeographyType geography, int initialMin, int initialMax, int maximum)
    {
        return new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Tundra,
            GeographyType = geography,
            InitialQuantityMin = initialMin,
            InitialQuantityMax = initialMax,
            MaximumQuantity = maximum,
            GrowthPercentage = 0.10m,
            SpreadLikelihood = 0.20m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 5
        };
    }
}
