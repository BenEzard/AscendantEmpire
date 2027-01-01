using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for the Fish asset.
/// </summary>
/// <remarks>
/// See <c>docs/design/campaign-map/map-resources.md</c>.
/// </remarks>
internal sealed class FishSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category Fish is listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _FOOD_CATEGORY_CODE = "food";

    /// <summary>
    /// The one Asset a shoal yields.
    /// </summary>
    private const string _FISH_ASSET = "Foodstuffs.Meat.Fish";

    #region Habitats
    /// <summary>
    /// Where fish shoal, and their values there, richest ceiling first.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One row per Biome, naming no Geography: every Geography of a water Biome is water, so a water resource can live in all of them.
    /// </para>
    /// <para>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </para>
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Ocean,
            InitialQuantityMin = 1_000,
            InitialQuantityMax = 5_000,
            MaximumQuantity = 5_000,
            GrowthPercentage = 0.10m,
            SpreadLikelihood = 0.20m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 5
        },
        new MapResourceHabitatDto
        {
            BiomeType = BiomeType.Coastal,
            InitialQuantityMin = 500,
            InitialQuantityMax = 2_500,
            MaximumQuantity = 2_500,
            GrowthPercentage = 0.10m,
            SpreadLikelihood = 0.20m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 5
        }
    ];
    #endregion

    /// <summary>
    /// Lower case, as the type was first authored in the MapResource Type Manager.
    /// </summary>
    public string Code => "fish";

    public IReadOnlyCollection<string> AssetCodes => [_FISH_ASSET];

    public int ItemCount => 1;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Fish",
            MapResourceCategoryCode = _FOOD_CATEGORY_CODE,

            IconPath = "/resources/food/fish_40px.png",

            IsRenewable = true,
            IsStratified = false,
            IsDistribution = false,

            IsWaterResource = true,

            ExtractionMethod = ExtractionMethod.Fish,
            CaptureLikelihood = null,
            RequiresResearchToExtract = true,

            // A shoal under open water is not seen from the bank, which is what the wider fuzzy range says: a Player's estimate of it is the roughest of any
            // resource seeded so far.
            IsLockedUntilTechnology = false,
            IsFoundOnSight = true,
            DiscoveryLikelihood = 1.0m,
            EstimationFuzzyFactorMin = 0.10m,
            EstimationFuzzyFactorMax = 0.30m,

            // A shoal fished out is gone: it never comes back, so there is nothing to stay dormant for either.
            SurvivalRounds = 0,
            ReseedLikelihood = 0m,

            Habitats = [.. _HABITATS],

            Yields =
            [
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_FISH_ASSET],
                    AmountPerUnit = 1,
                    IsEnabledByDefault = true
                }
            ]
        };
    }
}
