using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wild camel herds.
/// </summary>
/// <remarks>
/// <para>
/// Hunted for <see cref="AssetSeedData.CAMEL_MEAT"/>, bone and hides until RS-89 lets CamelDomestication move the herd to Capture, which is when it yields the live
/// <see cref="AssetSeedData.CAMEL"/>. The live Asset is seeded already but no yield names it yet.
/// </para>
/// <para>
/// A unit of quantity is one camel rather than one meal, so that a capture can later take whole animals. See <c>docs/design/campaign-map/map-resources.md</c>.
/// </para>
/// </remarks>
internal sealed class CamelsSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category camels are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";

    private const int _MEAT_PER_CAMEL = 20;
    private const int _BONE_PER_CAMEL = 2;
    private const int _HIDES_PER_CAMEL = 1;

    /// <summary>
    /// Where camels roam, and their values there: Arid and Desert only, the scrub holding the larger herds.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Arid,
            GeographyType = CampaignMapGeographyType.Flat,
            InitialQuantityMin = 10,
            InitialQuantityMax = 40,
            MaximumQuantity = 80,
            GrowthPercentage = 0.08m,
            SpreadLikelihood = 0.10m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 3
        },
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Arid,
            GeographyType = CampaignMapGeographyType.Hilly,
            InitialQuantityMin = 10,
            InitialQuantityMax = 30,
            MaximumQuantity = 60,
            GrowthPercentage = 0.08m,
            SpreadLikelihood = 0.10m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 3
        },
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Desert,
            GeographyType = CampaignMapGeographyType.Flat,
            InitialQuantityMin = 5,
            InitialQuantityMax = 25,
            MaximumQuantity = 50,
            GrowthPercentage = 0.05m,
            SpreadLikelihood = 0.05m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 2
        },
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Desert,
            GeographyType = CampaignMapGeographyType.Hilly,
            InitialQuantityMin = 5,
            InitialQuantityMax = 20,
            MaximumQuantity = 40,
            GrowthPercentage = 0.05m,
            SpreadLikelihood = 0.05m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 2
        }
    ];

    public string Code => "camels";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.CAMEL_MEAT, _BONE_ASSET, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Camels",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/camel_40px.png",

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
                    AssetId = assetIdsByCode[AssetSeedData.CAMEL_MEAT],
                    AmountPerUnit = _MEAT_PER_CAMEL,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_CAMEL,
                    IsEnabledByDefault = true
                },

                // Lost until HideScrapers switches it on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_CAMEL,
                    IsEnabledByDefault = false
                }
            ]
        };
    }
}
