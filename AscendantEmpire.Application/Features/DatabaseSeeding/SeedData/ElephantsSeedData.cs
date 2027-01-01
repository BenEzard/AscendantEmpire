using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wild elephant herds.
/// </summary>
/// <remarks>
/// <para>
/// Hunted for <see cref="AssetSeedData.BIG_GAME_MEAT"/>, ivory, bone and hides until Elephant Taming moves the herd to Capture (RS-89), which is when it yields
/// the live <see cref="AssetSeedData.ELEPHANT"/>. The live Asset is seeded already but no yield names it yet.
/// </para>
/// <para>
/// A unit of quantity is one elephant rather than one meal, so that a capture can later take whole animals. See <c>docs/design/campaign-map/map-resources.md</c>.
/// </para>
/// </remarks>
internal sealed class ElephantsSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category elephants are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";
    private const string _IVORY_ASSET = "RawMaterials.RawMaterials.Ivory";

    private const int _MEAT_PER_ELEPHANT = 100;
    private const int _IVORY_PER_ELEPHANT = 2;
    private const int _BONE_PER_ELEPHANT = 10;
    private const int _HIDES_PER_ELEPHANT = 3;

    /// <summary>
    /// Where elephants roam, and their values there: the savanna holding the larger herds, with smaller ones in woodland and jungle.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        Habitat(BiomeType.Grassland, CampaignMapGeographyType.Flat, initialMin: 5, initialMax: 15, maximum: 30),
        Habitat(BiomeType.Grassland, CampaignMapGeographyType.Hilly, initialMin: 3, initialMax: 10, maximum: 20),
        Habitat(BiomeType.Woodland, CampaignMapGeographyType.Flat, initialMin: 3, initialMax: 10, maximum: 20),
        Habitat(BiomeType.Woodland, CampaignMapGeographyType.Hilly, initialMin: 3, initialMax: 8, maximum: 15),
        Habitat(BiomeType.Jungle, CampaignMapGeographyType.Flat, initialMin: 3, initialMax: 10, maximum: 20),
        Habitat(BiomeType.Jungle, CampaignMapGeographyType.Hilly, initialMin: 3, initialMax: 8, maximum: 15)
    ];

    public string Code => "elephants";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.BIG_GAME_MEAT, _IVORY_ASSET, _BONE_ASSET, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Elephants",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/elephant_40px.png",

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

            // Slow breeders: a herd hunted out leaves stragglers for two Rounds, with a one-in-twenty chance each Round that they regroup.
            SurvivalRounds = 2,
            ReseedLikelihood = 0.05m,

            Habitats = [.. _HABITATS],

            Yields =
            [
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[AssetSeedData.BIG_GAME_MEAT],
                    AmountPerUnit = _MEAT_PER_ELEPHANT,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_IVORY_ASSET],
                    AmountPerUnit = _IVORY_PER_ELEPHANT,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_ELEPHANT,
                    IsEnabledByDefault = true
                },

                // Lost until HideScrapers switches it on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_ELEPHANT,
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
            GrowthPercentage = 0.03m,
            SpreadLikelihood = 0.05m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 2
        };
    }
}
