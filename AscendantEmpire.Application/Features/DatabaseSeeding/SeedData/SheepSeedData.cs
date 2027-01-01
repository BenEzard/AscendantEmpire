using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wild sheep flocks.
/// </summary>
/// <remarks>
/// <para>
/// Hunted for <see cref="AssetSeedData.MUTTON"/>, bone and hides until a domestication technology moves the flock to Capture (RS-89), which is when it yields
/// the live <see cref="AssetSeedData.SHEEP"/>. The live Asset is seeded already but no yield names it yet.
/// </para>
/// <para>
/// A unit of quantity is one sheep rather than one meal, so that a capture can later take whole animals. See <c>docs/design/campaign-map/map-resources.md</c>.
/// </para>
/// </remarks>
internal sealed class SheepSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category sheep are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";

    private const int _MUTTON_PER_SHEEP = 5;
    private const int _BONE_PER_SHEEP = 1;
    private const int _HIDES_PER_SHEEP = 1;

    /// <summary>
    /// Where wild sheep range, and their values there: the uplands of the grassland and the dry country, in small herds.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Wild sheep (mouflon, urial, argali) are hill animals; the great flocks of the flat pasture are what domestication makes of them, left to penned breeding (RS-97).
    /// </para>
    /// <para>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </para>
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Grassland,
            GeographyType = CampaignMapGeographyType.Hilly,
            InitialQuantityMin = 5,
            InitialQuantityMax = 25,
            MaximumQuantity = 50,
            GrowthPercentage = 0.10m,
            SpreadLikelihood = 0.10m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 3
        },
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Arid,
            GeographyType = CampaignMapGeographyType.Hilly,
            InitialQuantityMin = 5,
            InitialQuantityMax = 20,
            MaximumQuantity = 40,
            GrowthPercentage = 0.08m,
            SpreadLikelihood = 0.08m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 2
        }
    ];

    public string Code => "sheep";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.MUTTON, _BONE_ASSET, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Sheep",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/sheep_40px.png",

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

            // A flock hunted out leaves stragglers for two Rounds, with a one-in-five chance each Round that they regroup.
            SurvivalRounds = 2,
            ReseedLikelihood = 0.20m,

            Habitats = [.. _HABITATS],

            Yields =
            [
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[AssetSeedData.MUTTON],
                    AmountPerUnit = _MUTTON_PER_SHEEP,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_SHEEP,
                    IsEnabledByDefault = true
                },

                // Lost until HideScrapers switches it on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_SHEEP,
                    IsEnabledByDefault = false
                }
            ]
        };
    }
}
