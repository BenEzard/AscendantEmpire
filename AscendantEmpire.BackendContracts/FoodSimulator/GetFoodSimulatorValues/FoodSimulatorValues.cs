using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.FoodSimulator.GetFoodSimulatorValues;

namespace AscendantEmpire.BackendContracts.FoodSimulator.GetFoodSimulatorValues;

/// <inheritdoc cref="IFoodSimulatorValues" />
public record FoodSimulatorValues : IFoodSimulatorValues
{
    public required int MaxRounds { get; init; }
    public required int? SettlerSpawnSize { get; init; }
    public required IReadOnlyCollection<int> SchedulableTechnologyIds { get; init; }
    public required IReadOnlyCollection<IFoodSimulatorBiome> Biomes { get; init; }
    public required IReadOnlyCollection<IFoodSimulatorMapResourceType> MapResourceTypes { get; init; }
    public required decimal VillageBuildPoints { get; init; }
    public required decimal FoodPerNewPerson { get; init; }
    public required decimal GrowthCapPercent { get; init; }
    public required decimal StarvationSeverityPercent { get; init; }
    public required IReadOnlyCollection<IFoodSimulatorRation> Rations { get; init; }
    public required decimal RiverPercentPerEdge { get; init; }
    public required decimal MediumRiverFish { get; init; }
    public required decimal LargeRiverFish { get; init; }
    public required IReadOnlyCollection<IFoodSimulatorTakeRate> TakeRates { get; init; }
    public required decimal VillageHealingPercent { get; init; }
    public required decimal WildHealingPercent { get; init; }
    public required int GoldenAgeLengthInRounds { get; init; }
    public required decimal GoldenAgeGrowthCapPercent { get; init; }
    public required int GoldenAgeNewcomersPerRound { get; init; }
}

/// <inheritdoc cref="IFoodSimulatorBiome" />
public record FoodSimulatorBiome : IFoodSimulatorBiome
{
    public required BiomeType BiomeType { get; init; }
    public required decimal? RegenerationPercent { get; init; }
    public required int LabourRequirement { get; init; }
    public required IReadOnlyCollection<IFoodSimulatorBaseYield> BaseYields { get; init; }
}

/// <inheritdoc cref="IFoodSimulatorBaseYield" />
public record FoodSimulatorBaseYield(TileResource Resource, decimal Amount) : IFoodSimulatorBaseYield;

/// <inheritdoc cref="IFoodSimulatorMapResourceType" />
public record FoodSimulatorMapResourceType : IFoodSimulatorMapResourceType
{
    public required int Id { get; init; }
    public required string Code { get; init; }
    public required bool IsDistribution { get; init; }
    public required IReadOnlyCollection<IFoodSimulatorAssetYield> Yields { get; init; }
    public required IReadOnlyCollection<IFoodSimulatorHabitat> Habitats { get; init; }
}

/// <inheritdoc cref="IFoodSimulatorAssetYield" />
public record FoodSimulatorAssetYield(int AssetId, decimal AmountPerUnit) : IFoodSimulatorAssetYield;

/// <inheritdoc cref="IFoodSimulatorHabitat" />
public record FoodSimulatorHabitat : IFoodSimulatorHabitat
{
    public required BiomeType BiomeType { get; init; }
    public required CampaignMapGeographyType? GeographyType { get; init; }
    public required decimal MaximumQuantity { get; init; }
    public required decimal GrowthPercent { get; init; }
}

/// <inheritdoc cref="IFoodSimulatorRation" />
public record FoodSimulatorRation : IFoodSimulatorRation
{
    public required Ration Ration { get; init; }
    public required decimal ProductivityPercent { get; init; }
    public required decimal FertilityPercent { get; init; }
}

/// <inheritdoc cref="IFoodSimulatorTakeRate" />
public record FoodSimulatorTakeRate(ExtractionMethod Method, decimal Percent) : IFoodSimulatorTakeRate;
