using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wild horse herds.
/// </summary>
/// <remarks>
/// <para>
/// Hunted for <see cref="AssetSeedData.EQUINE_MEAT"/>, bone and hides until a domestication technology moves the herd to Capture (RS-89), which is when it yields
/// the live <see cref="AssetSeedData.HORSE"/>. The live Asset is seeded already but no yield names it yet.
/// </para>
/// <para>
/// A unit of quantity is one horse rather than one meal, so that a capture can later take whole animals. See <c>docs/design/campaign-map/map-resources.md</c>.
/// </para>
/// </remarks>
internal sealed class HorsesSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category horses are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";

    private const int _MEAT_PER_HORSE = 15;
    private const int _BONE_PER_HORSE = 2;
    private const int _HIDES_PER_HORSE = 1;

    /// <summary>
    /// Where horses roam, and their values there: Grassland only, the open plain holding the larger herds.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Grassland,
            GeographyType = CampaignMapGeographyType.Flat,
            InitialQuantityMin = 15,
            InitialQuantityMax = 60,
            MaximumQuantity = 120,
            GrowthPercentage = 0.10m,
            SpreadLikelihood = 0.15m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 4
        },
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Grassland,
            GeographyType = CampaignMapGeographyType.Hilly,
            InitialQuantityMin = 10,
            InitialQuantityMax = 40,
            MaximumQuantity = 80,
            GrowthPercentage = 0.10m,
            SpreadLikelihood = 0.10m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 3
        }
    ];

    public string Code => "horses";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.EQUINE_MEAT, _BONE_ASSET, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Horses",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/horse1_40px.png",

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
                    AmountPerUnit = _MEAT_PER_HORSE,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_HORSE,
                    IsEnabledByDefault = true
                },

                // Lost until HideScrapers switches it on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_HORSE,
                    IsEnabledByDefault = false
                }
            ]
        };
    }
}
