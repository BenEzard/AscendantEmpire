using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.BackendContracts.FoodSimulator.CompareFoodSimulation;

/// <summary>
/// A scenario to play twice, on the game's current values and with a trial's changes made to them.
/// </summary>
/// <remarks>
/// Amounts are on the display scale. Every member named Percent is a percentage, so 25 is 25%.
/// </remarks>
public record CompareFoodSimulationDto
{
    public required FoodSimulationScenarioDto Scenario { get; init; }

    /// <summary>The changes to try out. Anything left out keeps its current value.</summary>
    public FoodSimulationTrialDto Trial { get; init; } = new();
}

/// <summary>
/// The Settler, the land, when it founds its village, and how many Rounds to follow it.
/// </summary>
public record FoodSimulationScenarioDto
{
    public required int StartingTroops { get; init; }
    public decimal StartingForage { get; init; }
    public required FoodSimulationTileDto FoundingTile { get; init; }

    /// <summary>The rest of the village's territory in map order, row by row.</summary>
    public required IReadOnlyCollection<FoodSimulationTileDto> SurroundingTiles { get; init; }

    public int FoundOnRound { get; init; } = 1;

    /// <summary>Whether the Settler moves to a fresh tile every Turn until it founds.</summary>
    public bool MovesUntilFounding { get; init; }

    /// <summary>The share of its movement the Settler has left when it founds.</summary>
    public decimal MovementLeftWhenFoundingPercent { get; init; } = 100;

    public bool HasGoldenAge { get; init; } = true;
    public Ration ForceRation { get; init; } = Ration.Full;
    public Ration CivilianRation { get; init; } = Ration.Full;

    /// <summary>The technologies that arrive along the way. They count in both runs.</summary>
    public IReadOnlyCollection<FoodSimulationTechnologyDto> Technologies { get; init; } = [];

    public required int Rounds { get; init; }
}

/// <summary>
/// One tile of the village's territory.
/// </summary>
public record FoodSimulationTileDto
{
    public required BiomeType Biome { get; init; }
    public CampaignMapGeographyType Geography { get; init; } = CampaignMapGeographyType.Flat;
    public TileRivers Rivers { get; init; } = TileRivers.None;
    public IReadOnlyCollection<FoodSimulationPatchDto> Patches { get; init; } = [];
}

/// <summary>
/// One renewable MapResource patch on a tile.
/// </summary>
public record FoodSimulationPatchDto
{
    public required int MapResourceTypeId { get; init; }

    /// <summary>What it holds at the start. Not read for a Distribution.</summary>
    public decimal Quantity { get; init; }

    /// <summary>What a Distribution holds of each Asset at the start. Not read for any other kind.</summary>
    public IReadOnlyCollection<FoodSimulationAssetAmountDto> Amounts { get; init; } = [];
}

/// <summary>
/// An amount of one Asset.
/// </summary>
public record FoodSimulationAssetAmountDto(int AssetId, decimal Amount);

/// <summary>
/// One technology and the first Round its bonuses count in, from that Round's harvest.
/// </summary>
public record FoodSimulationTechnologyDto(int TechnologyId, int FromRound);
