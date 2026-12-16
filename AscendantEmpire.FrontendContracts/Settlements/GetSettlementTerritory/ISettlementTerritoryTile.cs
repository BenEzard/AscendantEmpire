using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.CampaignMaps;

namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

/// <summary>
/// One tile of a Settlement's territory, or of the ring around it.
/// </summary>
/// <remarks>
/// Everything about the ground is null on a tile the Player has never explored, which is a different answer from "nothing here".
/// </remarks>
public interface ISettlementTerritoryTile
{
    /// <summary>The tile's world-map coordinate, which is what river curves and map resources are keyed on.</summary>
    int X { get; }

    int Y { get; }

    /// <summary>
    /// Where the tile sits relative to the Settlement's own tile, taking the shorter way round any edge that wraps.
    /// </summary>
    /// <remarks>What the grid is laid out by, so a territory straddling a wrapping edge is drawn in one piece.</remarks>
    int OffsetX { get; }

    int OffsetY { get; }

    /// <summary>Whether the Settlement owns the tile. False for the ring around it.</summary>
    bool IsTerritory { get; }

    bool IsExplored { get; }

    /// <summary>Whether one of the Player's Observers can see the tile right now.</summary>
    bool IsObserved { get; }

    BiomeType? BiomeTypeId { get; }

    CampaignMapGeographyType? CampaignMapGeographyTypeId { get; }

    /// <summary>The tile's four river edges, or null where the tile is unexplored.</summary>
    ITileRivers? Rivers { get; }

    /// <summary>
    /// Who owns the tile, where the Player is entitled to know: their own territory, or a tile in sight. Null otherwise, and for unowned ground.
    /// </summary>
    int? OwnerPlayerId { get; }

    /// <summary>Whether another Player occupies the tile, which stops it being harvested. Only reported where <see cref="OwnerPlayerId"/> is.</summary>
    bool IsOccupied { get; }

    /// <summary>What stands on the tile now. Empty where the Player cannot see it: a ring tile out of sight carries no live structures.</summary>
    IReadOnlyCollection<ISettlementTerritoryStructure> Structures { get; }

    /// <summary>The Player's yields from the tile, or null where it is unexplored.</summary>
    ISettlementTerritoryYields? Yields { get; }
}
