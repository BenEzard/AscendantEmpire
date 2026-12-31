using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.FoodSimulator.Classes;

/// <summary>
/// One Settler Force to simulate: what it starts with, where and when it founds its village, and for how many Rounds to follow it.
/// </summary>
internal sealed record FoodSimulationScenario
{
    /// <summary>The Settler's troops at the start, all healthy.</summary>
    public required int StartingTroops { get; init; }

    /// <summary>The Forage the Settler carries at the start.</summary>
    public ScaledAmount StartingForage { get; init; } = ScaledAmount.Zero;

    /// <summary>The tile the village is founded on.</summary>
    public required FoodSimulationTile FoundingTile { get; init; }

    /// <summary>
    /// The rest of the village's territory.
    /// </summary>
    /// <remarks>
    /// In map order, row by row, since the game settles a tie between two equally good tiles by the lower tile id.
    /// </remarks>
    public required IReadOnlyList<FoodSimulationTile> SurroundingTiles { get; init; }

    /// <summary>The Round whose Turn the Settler founds its village in.</summary>
    public int FoundOnRound { get; init; } = 1;

    /// <summary>
    /// Whether the Settler travels until it founds, rather than waiting on the founding tile.
    /// </summary>
    /// <remarks>
    /// Each Turn takes it to a tile nobody has fed on: a copy of the founding tile's Biome and Geography with no river or patches, and the founding tile itself on
    /// the Turn it founds.
    /// </remarks>
    public bool MovesUntilFounding { get; init; }

    /// <summary>The share of its movement the Settler has left when it founds, which is the share of a full Turn's work it does that Turn.</summary>
    public ScaledPercent MovementLeftWhenFounding { get; init; } = ScaledPercent.FromWholePercent(100);

    /// <summary>
    /// Whether finishing the village starts a golden age, as a Player's first village does.
    /// </summary>
    public bool HasGoldenAge { get; init; } = true;

    public Ration ForceRation { get; init; } = Ration.Full;

    public Ration CivilianRation { get; init; } = Ration.Full;

    /// <summary>The technologies the Player discovers along the way. Their prerequisites are not checked.</summary>
    public IReadOnlyList<FoodSimulationTechnology> Technologies { get; init; } = [];

    /// <summary>The number of Rounds to run, unless the Settler or its village comes to an end first.</summary>
    public required int Rounds { get; init; }
}

/// <summary>
/// One technology and the first Round its grants count in, from that Round's harvest.
/// </summary>
/// <remarks>
/// The game discovers a technology at the end of a Turn, so this is the Round after its discovery. Round 1 is a technology held from the start.
/// </remarks>
internal sealed record FoodSimulationTechnology(int TechnologyId, int FromRound);

/// <summary>
/// One tile of a simulated village's territory.
/// </summary>
internal sealed record FoodSimulationTile(BiomeType Biome)
{
    /// <summary>Decides which habitat covers the tile's patches, and whether the tile is water.</summary>
    public CampaignMapGeographyType Geography { get; init; } = CampaignMapGeographyType.Flat;

    public TileRivers Rivers { get; init; } = TileRivers.None;

    public IReadOnlyList<FoodSimulationPatch> Patches { get; init; } = [];
}

/// <summary>
/// One renewable MapResource patch on a simulated tile, already discovered.
/// </summary>
/// <remarks>
/// Where its type requires research it gives nothing until one of the scenario's technologies opens the type.
/// </remarks>
internal sealed record FoodSimulationPatch(int MapResourceTypeId)
{
    /// <summary>What the patch holds at the start, in units of the patch. Not read for a Distribution.</summary>
    public ScaledAmount Quantity { get; init; } = ScaledAmount.Zero;

    /// <summary>What a Distribution holds of each Asset at the start. Not read for any other kind.</summary>
    public IReadOnlyDictionary<int, ScaledAmount> AmountByAssetId { get; init; } = new Dictionary<int, ScaledAmount>();
}
