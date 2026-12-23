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
    /// Where sheep graze, and their values there: Grassland only, the open pasture holding the larger flocks.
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
            InitialQuantityMin = 30,
            InitialQuantityMax = 150,
            MaximumQuantity = 300,
            GrowthPercentage = 0.15m,
            SpreadLikelihood = 0.15m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 4
        },
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Grassland,
            GeographyType = CampaignMapGeographyType.Hilly,
            InitialQuantityMin = 30,
            InitialQuantityMax = 120,
            MaximumQuantity = 250,
            GrowthPercentage = 0.15m,
            SpreadLikelihood = 0.15m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 4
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
            RequiresResearchToExtract = false,

            IsDiscoverableByDefault = true,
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
