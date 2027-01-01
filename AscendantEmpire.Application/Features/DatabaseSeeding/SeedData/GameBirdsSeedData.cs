using AscendantEmpire.BackendContracts.MapResources.AddOrUpdateMapResourceType;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// Seed data for game birds, standing for partridge, grouse, pheasant and wildfowl.
/// </summary>
/// <remarks>
/// Hunted for <see cref="AssetSeedData.POULTRY"/>, bone and <see cref="AssetSeedData.FEATHERS"/>, and only ever hunted: these birds were never domesticated,
/// so they have no live Asset and no Capture to come.
/// </remarks>
internal sealed class GameBirdsSeedData : IMapResourceTypeSeed
{
    /// <summary>
    /// The category game birds are listed under in the MapResource Type Manager, seeded by <see cref="MapResourceCategorySeedData"/>.
    /// </summary>
    private const string _ANIMALS_CATEGORY_CODE = "animals";

    private const string _BONE_ASSET = "RawMaterials.RawMaterials.Bone";

    private const int _POULTRY_PER_BIRD = 1;
    private const int _BONE_PER_BIRD = 1;
    private const int _FEATHERS_PER_BIRD = 1;

    /// <summary>
    /// Where game birds range: thickest on the grassland and in the open woodland, and thinner in the forest, the jungle, the dry scrub and the tundra.
    /// </summary>
    /// <remarks>
    /// Quantities are logical units, scaled by <c>ScaledAmount.Scale</c> on the way into the database.
    /// </remarks>
    private static readonly MapResourceHabitatDto[] _HABITATS =
    [
        Habitat(BiomeType.Grassland, CampaignMapGeographyType.Flat, initialMin: 40, initialMax: 150, maximum: 300),
        Habitat(BiomeType.Grassland, CampaignMapGeographyType.Hilly, initialMin: 40, initialMax: 120, maximum: 250),
        Habitat(BiomeType.Woodland, CampaignMapGeographyType.Flat, initialMin: 40, initialMax: 150, maximum: 300),
        Habitat(BiomeType.Woodland, CampaignMapGeographyType.Hilly, initialMin: 40, initialMax: 120, maximum: 250),
        Habitat(BiomeType.Forest, CampaignMapGeographyType.Flat, initialMin: 30, initialMax: 100, maximum: 200),
        Habitat(BiomeType.Forest, CampaignMapGeographyType.Hilly, initialMin: 30, initialMax: 100, maximum: 200),
        Habitat(BiomeType.Jungle, CampaignMapGeographyType.Flat, initialMin: 20, initialMax: 60, maximum: 120),
        Habitat(BiomeType.Jungle, CampaignMapGeographyType.Hilly, initialMin: 20, initialMax: 60, maximum: 120),
        Habitat(BiomeType.Arid, CampaignMapGeographyType.Flat, initialMin: 10, initialMax: 40, maximum: 80),
        Habitat(BiomeType.Arid, CampaignMapGeographyType.Hilly, initialMin: 10, initialMax: 50, maximum: 100),
        Habitat(BiomeType.Tundra, CampaignMapGeographyType.Flat, initialMin: 10, initialMax: 40, maximum: 80),
        Habitat(BiomeType.Tundra, CampaignMapGeographyType.Hilly, initialMin: 10, initialMax: 50, maximum: 100)
    ];

    public string Code => "game-birds";

    public IReadOnlyCollection<string> AssetCodes => [AssetSeedData.POULTRY, _BONE_ASSET, AssetSeedData.FEATHERS];

    public int ItemCount => AssetCodes.Count;

    public AddOrUpdateMapResourceTypeDto Build(IReadOnlyDictionary<string, int> assetIdsByCode)
    {
        return new AddOrUpdateMapResourceTypeDto
        {
            Code = Code,
            DisplayName = "Game Birds",
            MapResourceCategoryCode = _ANIMALS_CATEGORY_CODE,

            IconPath = "/resources/animals/grouse_40px.png",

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

            // Birds shot out leave stragglers for three Rounds, with a one-in-four chance each Round that they breed back.
            SurvivalRounds = 3,
            ReseedLikelihood = 0.25m,

            Habitats = [.. _HABITATS],

            Yields =
            [
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[AssetSeedData.POULTRY],
                    AmountPerUnit = _POULTRY_PER_BIRD,
                    IsEnabledByDefault = true
                },
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[_BONE_ASSET],
                    AmountPerUnit = _BONE_PER_BIRD,
                    IsEnabledByDefault = true
                },

                // Lost until a technology switches it on, which waits on RS-91.
                new MapResourceTypeYieldDto
                {
                    AssetId = assetIdsByCode[AssetSeedData.FEATHERS],
                    AmountPerUnit = _FEATHERS_PER_BIRD,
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
            GrowthPercentage = 0.20m,
            SpreadLikelihood = 0.15m,
            SpreadLimitMin = 1,
            SpreadLimitMax = 5
        };
    }
}
