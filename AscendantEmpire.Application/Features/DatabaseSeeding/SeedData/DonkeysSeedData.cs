using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wild donkey herds, the wild ass of the dry country.
/// </summary>
/// <remarks>
/// <para>
/// Hunted for <see cref="AssetSeedData.EQUINE_MEAT"/>, bone and hides until DonkeyDomestication moves the herd to Capture (RS-89), which is when it yields the live
/// <see cref="AssetSeedData.DONKEY"/>. The live Asset is seeded already but no yield names it yet.
/// </para>
/// <para>
/// A unit of quantity is one donkey rather than one meal, so that a capture can later take whole animals. See <c>docs/design/campaign-map/map-resources.md</c>.
/// </para>
/// </remarks>
internal sealed class DonkeysSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category donkeys are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";

    private const int _MEAT_PER_DONKEY = 8;
    private const int _BONE_PER_DONKEY = 1;
    private const int _HIDES_PER_DONKEY = 1;

    /// <summary>
    /// Where donkeys roam, and their values there: Arid and Desert only, in small bands, the scrub holding more than the open desert.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        Habitat(BiomeType.Arid, CampaignMapGeographyType.Flat, initialMin: 5, initialMax: 20, maximum: 40, growth: 0.08m),
        Habitat(BiomeType.Arid, CampaignMapGeographyType.Hilly, initialMin: 5, initialMax: 20, maximum: 40, growth: 0.08m),
        Habitat(BiomeType.Desert, CampaignMapGeographyType.Flat, initialMin: 3, initialMax: 12, maximum: 25, growth: 0.05m),
        Habitat(BiomeType.Desert, CampaignMapGeographyType.Hilly, initialMin: 3, initialMax: 12, maximum: 25, growth: 0.05m)
    ];

    public string Code => "donkeys";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.EQUINE_MEAT, _BONE_ASSET, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Donkeys",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/donkey_40px.png",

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
                    AssetId = assetIdsByCode[AssetSeedData.EQUINE_MEAT],
                    AmountPerUnit = _MEAT_PER_DONKEY,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_DONKEY,
                    IsEnabledByDefault = true
                },

                // Lost until HideScrapers switches it on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_DONKEY,
                    IsEnabledByDefault = false
                }
            ]
        };
    }

    private static MapResourceHabitatDto Habitat(BiomeType biome, CampaignMapGeographyType geography, int initialMin, int initialMax, int maximum, decimal growth)
    {
        return new MapResourceHabitatDto
        {
            BiomeType = biome,
            GeographyType = geography,
            InitialQuantityMin = initialMin,
            InitialQuantityMax = initialMax,
            MaximumQuantity = maximum,
            GrowthPercentage = growth,
            SpreadLikelihood = 0.08m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 2
        };
    }
}
