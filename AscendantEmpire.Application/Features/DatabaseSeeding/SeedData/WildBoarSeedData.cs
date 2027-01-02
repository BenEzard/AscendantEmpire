using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wild boar, the wild ancestor of the pig.
/// </summary>
/// <remarks>
/// <para>
/// Hunted for <see cref="AssetSeedData.PORK"/>, bone and hides until Pig Domestication moves the herd to Capture (RS-89), which is when it yields the live
/// <see cref="AssetSeedData.PIG"/>. The live Asset is seeded already but no yield names it yet.
/// </para>
/// <para>
/// A unit of quantity is one boar rather than one meal, so that a capture can later take whole animals. See <c>docs/design/campaign-map/animals.md</c>.
/// </para>
/// </remarks>
internal sealed class WildBoarSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category boar are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";

    private const int _PORK_PER_BOAR = 8;
    private const int _BONE_PER_BOAR = 1;
    private const int _HIDES_PER_BOAR = 1;

    /// <summary>
    /// Where boar root, and their values there: under tree cover, in small groups, thinner in the jungle and on the hills.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        Habitat(BiomeType.Forest, CampaignMapGeographyType.Flat, initialMin: 10, initialMax: 40, maximum: 80),
        Habitat(BiomeType.Forest, CampaignMapGeographyType.Hilly, initialMin: 10, initialMax: 30, maximum: 60),
        Habitat(BiomeType.Woodland, CampaignMapGeographyType.Flat, initialMin: 10, initialMax: 40, maximum: 80),
        Habitat(BiomeType.Woodland, CampaignMapGeographyType.Hilly, initialMin: 10, initialMax: 30, maximum: 60),
        Habitat(BiomeType.Jungle, CampaignMapGeographyType.Flat, initialMin: 10, initialMax: 30, maximum: 60),
        Habitat(BiomeType.Jungle, CampaignMapGeographyType.Hilly, initialMin: 5, initialMax: 20, maximum: 40)
    ];

    public string Code => "wild-boar";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.PORK, _BONE_ASSET, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Wild Boar",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/boar_40px.png",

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

            // A herd hunted out leaves stragglers for three Rounds, with a one-in-four chance each Round that they regroup.
            SurvivalRounds = 3,
            ReseedLikelihood = 0.25m,

            Habitats = [.. _HABITATS],

            Yields =
            [
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[AssetSeedData.PORK],
                    AmountPerUnit = _PORK_PER_BOAR,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_BOAR,
                    IsEnabledByDefault = true
                },

                // Lost until HideScrapers switches it on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_BOAR,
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
            GrowthPercentage = 0.15m,
            SpreadLikelihood = 0.10m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 3
        };
    }
}
