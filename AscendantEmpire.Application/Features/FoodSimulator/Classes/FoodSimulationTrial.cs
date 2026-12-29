using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.FoodSimulator.Classes;

/// <summary>
/// The changes to try out in a food simulation. Anything left unset, or missing from a dictionary, keeps the game's current value.
/// </summary>
internal sealed record FoodSimulationTrial
{
    public IReadOnlyDictionary<BiomeType, FoodSimulationBiomeTrial> Biomes { get; init; } = new Dictionary<BiomeType, FoodSimulationBiomeTrial>();

    /// <summary>Changes to renewable MapResource types, by id.</summary>
    public IReadOnlyDictionary<int, FoodSimulationMapResourceTrial> MapResourceTypes { get; init; } = new Dictionary<int, FoodSimulationMapResourceTrial>();

    public ScaledAmount? VillageBuildPoints { get; init; }

    public long? FoodPerNewPerson { get; init; }
    public int? GrowthRatePerThousand { get; init; }
    public long? StarvationSeverityPerThousand { get; init; }

    public IReadOnlyDictionary<Ration, int> ProductivityPerThousand { get; init; } = new Dictionary<Ration, int>();
    public IReadOnlyDictionary<Ration, int> FertilityPerThousand { get; init; } = new Dictionary<Ration, int>();

    public ScaledPercent? RiverPercentPerEdge { get; init; }
    public ScaledAmount? MediumRiverFish { get; init; }
    public ScaledAmount? LargeRiverFish { get; init; }

    public IReadOnlyDictionary<ExtractionMethod, ScaledPercent> StripRates { get; init; } = new Dictionary<ExtractionMethod, ScaledPercent>();

    public decimal? VillageHealingRate { get; init; }
    public decimal? WildHealingRate { get; init; }

    public int? GoldenAgeLengthInRounds { get; init; }
    public int? GoldenAgeGrowthRatePerThousand { get; init; }
    public int? GoldenAgeNewcomersPerRound { get; init; }

    /// <summary>Hand-entered bonuses, for what no technology grants yet.</summary>
    public FoodSimulationModifierSchedule Modifiers { get; init; } = new();
}

/// <summary>
/// The changes to one Biome.
/// </summary>
internal sealed record FoodSimulationBiomeTrial
{
    public IReadOnlyDictionary<TileResource, ScaledAmount> BaseValues { get; init; } = new Dictionary<TileResource, ScaledAmount>();
    public decimal? RegenerationPercent { get; init; }
    public int? LabourRequirement { get; init; }
}

/// <summary>
/// The changes to one renewable MapResource type.
/// </summary>
internal sealed record FoodSimulationMapResourceTrial
{
    public IReadOnlyDictionary<int, ScaledAmount> AmountPerUnitByAssetId { get; init; } = new Dictionary<int, ScaledAmount>();
    public IReadOnlyList<FoodSimulationHabitatTrial> Habitats { get; init; } = [];
}

/// <summary>
/// The changes to one of a MapResource type's habitats, which the Biome and Geography name exactly as the catalogue does.
/// </summary>
internal sealed record FoodSimulationHabitatTrial(BiomeType Biome, CampaignMapGeographyType? Geography)
{
    /// <summary>The ceiling a patch regrows to, which also sets how much a village strips. The scenario sets what a patch starts with.</summary>
    public ScaledAmount? MaximumQuantity { get; init; }

    public decimal? GrowthPercentage { get; init; }
}

/// <summary>
/// Modifiers and the Rounds they arrive in.
/// </summary>
internal sealed record FoodSimulationModifierSchedule
{
    public IReadOnlyList<FoodSimulationArrival<YieldModifier>> Yields { get; init; } = [];
    public IReadOnlyList<FoodSimulationArrival<LabourModifier>> Labour { get; init; } = [];
    public IReadOnlyList<FoodSimulationArrival<ExtractionModifier>> Extraction { get; init; } = [];
}

/// <summary>
/// One modifier, applied from the harvest of the Round it arrives in.
/// </summary>
internal sealed record FoodSimulationArrival<TModifier>(int FromRound, TModifier Modifier);
