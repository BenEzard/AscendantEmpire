using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.BackendContracts.FoodSimulator.CompareFoodSimulation;

/// <summary>
/// The changes to try out. Anything null or left out keeps the game's current value, and nothing here is ever saved.
/// </summary>
public record FoodSimulationTrialDto
{
    public IReadOnlyCollection<FoodSimulationBiomeTrialDto> Biomes { get; init; } = [];
    public IReadOnlyCollection<FoodSimulationMapResourceTrialDto> MapResourceTypes { get; init; } = [];
    public decimal? VillageBuildPoints { get; init; }
    public long? FoodPerNewPerson { get; init; }
    public decimal? GrowthCapPercent { get; init; }
    public decimal? StarvationSeverityPercent { get; init; }
    public IReadOnlyCollection<FoodSimulationRationTrialDto> Rations { get; init; } = [];
    public decimal? RiverPercentPerEdge { get; init; }
    public IReadOnlyCollection<FoodSimulationTakeRateTrialDto> TakeRates { get; init; } = [];
    public decimal? VillageHealingPercent { get; init; }
    public decimal? WildHealingPercent { get; init; }
    public int? GoldenAgeLengthInRounds { get; init; }
    public decimal? GoldenAgeGrowthCapPercent { get; init; }
    public int? GoldenAgeNewcomersPerRound { get; init; }

    /// <summary>Hand-entered bonuses, which count only in the trial's run.</summary>
    public IReadOnlyCollection<FoodSimulationYieldModifierDto> YieldModifiers { get; init; } = [];
    public IReadOnlyCollection<FoodSimulationLabourModifierDto> LabourModifiers { get; init; } = [];
    public IReadOnlyCollection<FoodSimulationTakeRateModifierDto> TakeRateModifiers { get; init; } = [];
    public IReadOnlyCollection<FoodSimulationPatchYieldModifierDto> PatchYieldModifiers { get; init; } = [];
}

/// <summary>
/// The changes to one Biome.
/// </summary>
public record FoodSimulationBiomeTrialDto
{
    public required BiomeType BiomeType { get; init; }
    public decimal? RegenerationPercent { get; init; }
    public int? LabourRequirement { get; init; }
    public IReadOnlyCollection<FoodSimulationBaseYieldDto> BaseYields { get; init; } = [];
}

/// <summary>
/// A new base yield of one resource.
/// </summary>
public record FoodSimulationBaseYieldDto(TileResource Resource, decimal Amount);

/// <summary>
/// The changes to one renewable MapResource type.
/// </summary>
public record FoodSimulationMapResourceTrialDto
{
    public required int MapResourceTypeId { get; init; }

    /// <summary>What a unit gives of each Asset changed.</summary>
    public IReadOnlyCollection<FoodSimulationAssetAmountDto> AmountsPerUnit { get; init; } = [];
    public IReadOnlyCollection<FoodSimulationHabitatTrialDto> Habitats { get; init; } = [];
}

/// <summary>
/// The changes to one habitat, which the Biome and Geography name exactly as the catalogue does.
/// </summary>
public record FoodSimulationHabitatTrialDto
{
    public required BiomeType BiomeType { get; init; }
    public CampaignMapGeographyType? GeographyType { get; init; }
    public decimal? MaximumQuantity { get; init; }
    public decimal? GrowthPercent { get; init; }
}

/// <summary>
/// The changes to one ration.
/// </summary>
public record FoodSimulationRationTrialDto
{
    public required Ration Ration { get; init; }
    public decimal? ProductivityPercent { get; init; }
    public decimal? FertilityPercent { get; init; }
}

/// <summary>
/// A new take rate for one extraction method.
/// </summary>
public record FoodSimulationTakeRateTrialDto(ExtractionMethod Method, decimal Percent);

/// <summary>
/// A yield bonus.
/// </summary>
/// <param name="Biome">Null for every Biome.</param>
public record FoodSimulationYieldModifierDto(int FromRound, TileResource Resource, BiomeType? Biome, decimal Flat, decimal Percent);

/// <summary>
/// A change to the workers a tile needs.
/// </summary>
/// <param name="Biome">Null for every Biome.</param>
/// <param name="Flat">In workers.</param>
public record FoodSimulationLabourModifierDto(int FromRound, BiomeType? Biome, decimal Flat, decimal Percent);

/// <summary>
/// A change to how fast patches are taken from.
/// </summary>
/// <param name="Method">Null for every method.</param>
/// <param name="Flat">In percentage points.</param>
public record FoodSimulationTakeRateModifierDto(int FromRound, ExtractionMethod? Method, decimal Flat, decimal Percent);

/// <summary>
/// A bonus to what patches of one MapResource type give.
/// </summary>
/// <param name="Biome">Null for every Biome.</param>
/// <param name="Geography">Null for every Geography.</param>
/// <param name="MaximumBonusPercent">The most the bonus can be, in percentage points. The simulator plays half of it, which is what the game's roll averages.</param>
public record FoodSimulationPatchYieldModifierDto(int FromRound, int MapResourceTypeId, BiomeType? Biome, CampaignMapGeographyType? Geography, decimal MaximumBonusPercent);
