using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.FoodSimulator.Classes;

/// <summary>
/// The catalogue figures and game rules a food simulation runs on.
/// </summary>
/// <remarks>
/// Kept apart from the scenario so the same scenario can be run against the live catalogue and against an altered copy of it.
/// </remarks>
internal sealed record FoodSimulationValues
{
    public required IReadOnlyDictionary<BiomeType, FoodSimulationBiome> Biomes { get; init; }

    /// <summary>The Geographies that make a tile water whatever its Biome.</summary>
    public required IReadOnlySet<CampaignMapGeographyType> WaterGeographies { get; init; }

    public required IReadOnlyDictionary<SustenanceResource, int> SustenanceAssetIds { get; init; }

    public required IReadOnlyDictionary<MaterialResource, int> MaterialAssetIds { get; init; }

    /// <summary>The storage class of every Asset a Settlement can bank. An Asset missing from it cannot be banked.</summary>
    public required IReadOnlyDictionary<int, int> StorageClassIdByBankableAssetId { get; init; }

    /// <summary>The renewable MapResource types by id.</summary>
    public required IReadOnlyDictionary<int, FoodSimulationMapResourceType> MapResourceTypes { get; init; }

    /// <summary>What a Settlement's people eat.</summary>
    public required FoodSimulationDiet CivilianDiet { get; init; }

    public required FoodSimulationSettler Settler { get; init; }

    /// <summary>The work a village takes to build.</summary>
    public required ScaledAmount VillageBuildPoints { get; init; }

    /// <summary>The yield bonuses each technology grants, by its id. A technology that grants none is absent.</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<YieldModifier>> YieldModifiersByTechnologyId { get; init; } = new Dictionary<int, IReadOnlyList<YieldModifier>>();

    /// <summary>The bonuses to what patches give that each technology grants, by its id. A technology that grants none is absent.</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<PatchYieldBonus>> PatchYieldBonusesByTechnologyId { get; init; } = new Dictionary<int, IReadOnlyList<PatchYieldBonus>>();

    /// <summary>The MapResource types each technology lets the Player extract, by its id. A technology that opens none is absent.</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<int>> ExtractableTypeIdsByTechnologyId { get; init; } = new Dictionary<int, IReadOnlyList<int>>();

    /// <summary>The technologies that change something here, which are the ones a scenario can schedule.</summary>
    public IEnumerable<int> SchedulableTechnologyIds => YieldModifiersByTechnologyId.Keys.Union(PatchYieldBonusesByTechnologyId.Keys).Union(ExtractableTypeIdsByTechnologyId.Keys);

    public FoodSimulationRules Rules { get; init; } = new();

    /// <summary>Hand-entered modifiers, which only a trial has.</summary>
    public FoodSimulationModifierSchedule Modifiers { get; init; } = new();
}

/// <summary>
/// What a Biome offers, how fast it regrows, and the workers it takes.
/// </summary>
/// <param name="BaseValues">The Biome's base yields. A resource it does not have is absent.</param>
internal sealed record FoodSimulationBiome(
    bool IsWater,
    decimal? RegenerationPercent,
    int LabourRequirement,
    IReadOnlyDictionary<TileResource, ScaledAmount> BaseValues);

/// <summary>
/// What one person or troop eats in a Round.
/// </summary>
/// <param name="RationsPerPerson">The rations one of them needs on a full ration.</param>
/// <param name="RationCostByAssetId">What one ration costs in each Asset of the Food set, raw.</param>
internal sealed record FoodSimulationDiet(ScaledAmount RationsPerPerson, IReadOnlyDictionary<int, long> RationCostByAssetId);

/// <summary>
/// The Settler template's figures.
/// </summary>
internal sealed record FoodSimulationSettler(ScaledAmount Power, ScaledAmount CampaignMovementPoints, FoodSimulationDiet Diet)
{
    /// <summary>The troops a Settler starts a Game with, or <see langword="null"/> where the catalogue sets none. The scenario decides how many are simulated.</summary>
    public int? SpawnSize { get; init; }
}

/// <summary>
/// One renewable MapResource type.
/// </summary>
internal sealed record FoodSimulationMapResourceType(
    int Id,
    string Code,
    ExtractionMethod ExtractionMethod,
    bool IsDistribution,
    IReadOnlyList<FoodSimulationYield> Yields,
    IReadOnlyList<RenewableHabitat> Habitats)
{
    /// <summary>Whether its patches give nothing until a technology opens the type.</summary>
    public bool RequiresResearchToExtract { get; init; }
}

/// <summary>
/// One Asset a unit of a MapResource gives.
/// </summary>
/// <param name="AmountPerUnit">The amount of the Asset per unit, raw.</param>
internal sealed record FoodSimulationYield(int AssetId, long AmountPerUnit, bool IsEnabledByDefault);
