using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.FrontendContracts.FoodSimulator.GetFoodSimulatorValues;

/// <summary>
/// The figures the game plays with now, for the Food Resource Simulator to start each trial value at.
/// </summary>
/// <remarks>
/// Amounts are on the display scale. Every member named Percent is a percentage, so 25 is 25%.
/// </remarks>
public interface IFoodSimulatorValues
{
    /// <summary>The most Rounds one simulation can run for.</summary>
    int MaxRounds { get; }

    /// <summary>The troops a Settler starts a Game with, or null where the catalogue sets none.</summary>
    int? SettlerSpawnSize { get; }

    /// <summary>The technologies a scenario can schedule, which are the ones that grant a yield bonus.</summary>
    IReadOnlyCollection<int> SchedulableTechnologyIds { get; }

    IReadOnlyCollection<IFoodSimulatorBiome> Biomes { get; }

    /// <summary>The renewable MapResource types.</summary>
    IReadOnlyCollection<IFoodSimulatorMapResourceType> MapResourceTypes { get; }

    decimal VillageBuildPoints { get; }

    /// <summary>The surplus rations that buy one new person.</summary>
    decimal FoodPerNewPerson { get; }

    decimal GrowthCapPercent { get; }

    /// <summary>The share who fall sick or die in a Round with no food at all.</summary>
    decimal StarvationSeverityPercent { get; }

    IReadOnlyCollection<IFoodSimulatorRation> Rations { get; }

    decimal RiverPercentPerEdge { get; }
    decimal MediumRiverFish { get; }
    decimal LargeRiverFish { get; }

    /// <summary>The share of what a patch held when first worked that is taken each Round, for each method a village works.</summary>
    IReadOnlyCollection<IFoodSimulatorTakeRate> TakeRates { get; }

    decimal VillageHealingPercent { get; }

    /// <summary>The Settler's healing, on land nobody owns.</summary>
    decimal WildHealingPercent { get; }

    int GoldenAgeLengthInRounds { get; }
    decimal GoldenAgeGrowthCapPercent { get; }
    int GoldenAgeNewcomersPerRound { get; }
}

/// <summary>
/// One Biome's figures.
/// </summary>
public interface IFoodSimulatorBiome
{
    BiomeType BiomeType { get; }

    /// <summary>Null where the Biome has no food to regrow.</summary>
    decimal? RegenerationPercent { get; }

    int LabourRequirement { get; }

    /// <summary>The base yields. A resource the Biome does not have is absent.</summary>
    IReadOnlyCollection<IFoodSimulatorBaseYield> BaseYields { get; }
}

/// <summary>
/// What a Biome's tile yields of one resource.
/// </summary>
public interface IFoodSimulatorBaseYield
{
    TileResource Resource { get; }
    decimal Amount { get; }
}

/// <summary>
/// One renewable MapResource type's figures.
/// </summary>
public interface IFoodSimulatorMapResourceType
{
    int Id { get; }
    string Code { get; }

    /// <summary>Whether a patch holds an amount of each Asset, rather than one quantity.</summary>
    bool IsDistribution { get; }

    IReadOnlyCollection<IFoodSimulatorAssetYield> Yields { get; }
    IReadOnlyCollection<IFoodSimulatorHabitat> Habitats { get; }
}

/// <summary>
/// One Asset a unit of a MapResource gives.
/// </summary>
public interface IFoodSimulatorAssetYield
{
    int AssetId { get; }
    decimal AmountPerUnit { get; }
}

/// <summary>
/// Where a MapResource type can exist, and its figures there.
/// </summary>
public interface IFoodSimulatorHabitat
{
    BiomeType BiomeType { get; }

    /// <summary>Null for every Geography the Biome has no habitat of its own for.</summary>
    CampaignMapGeographyType? GeographyType { get; }

    decimal MaximumQuantity { get; }
    decimal GrowthPercent { get; }
}

/// <summary>
/// What one ration does to those on it.
/// </summary>
public interface IFoodSimulatorRation
{
    Ration Ration { get; }
    decimal ProductivityPercent { get; }
    decimal FertilityPercent { get; }
}

/// <summary>
/// How fast one extraction method takes from a patch.
/// </summary>
public interface IFoodSimulatorTakeRate
{
    ExtractionMethod Method { get; }
    decimal Percent { get; }
}
