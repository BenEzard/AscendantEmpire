using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for wild ibex, the wild goat of the crags.
/// </summary>
/// <remarks>
/// <para>
/// Hunted for <see cref="AssetSeedData.GOAT_MEAT"/>, bone and hides, and only ever hunted: the ibex was never domesticated, so it has no live Asset and no
/// Capture to come.
/// </para>
/// <para>
/// Hilly ground only, because Mountainous tiles cannot be entered (<c>CampaignGeography.IsTraversable</c>), so a herd placed there could never be hunted.
/// </para>
/// </remarks>
internal sealed class IbexSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category ibex are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";
    private const string _HIDES_ASSET = "RawMaterials.RawMaterials.Hides";

    private const int _MEAT_PER_IBEX = 6;
    private const int _BONE_PER_IBEX = 1;
    private const int _HIDES_PER_IBEX = 1;

    /// <summary>
    /// Where ibex range: the rugged high ground of the dry country, the steppe, the forests and the tundra, in small herds.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        Habitat(BiomeType.Arid),
        Habitat(BiomeType.Desert),
        Habitat(BiomeType.Grassland),
        Habitat(BiomeType.Forest),
        Habitat(BiomeType.Tundra)
    ];

    public string Code => "ibex";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.GOAT_MEAT, _BONE_ASSET, _HIDES_ASSET];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Ibex",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/ibex_40px.png",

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
                    AssetId = assetIdsByCode[AssetSeedData.GOAT_MEAT],
                    AmountPerUnit = _MEAT_PER_IBEX,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_IBEX,
                    IsEnabledByDefault = true
                },

                // Lost until HideScrapers switches it on, which waits on RS-91 for technologies to write yield switches.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_HIDES_ASSET],
                    AmountPerUnit = _HIDES_PER_IBEX,
                    IsEnabledByDefault = false
                }
            ]
        };
    }

    private static MapResourceHabitatDto Habitat(BiomeType biome)
    {
        return new MapResourceHabitatDto
        {
            BiomeType = biome,
            GeographyType = CampaignMapGeographyType.Hilly,
            InitialQuantityMin = 5,
            InitialQuantityMax = 20,
            MaximumQuantity = 40,
            GrowthPercentage = 0.06m,
            SpreadLikelihood = 0.08m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 2
        };
    }
}
