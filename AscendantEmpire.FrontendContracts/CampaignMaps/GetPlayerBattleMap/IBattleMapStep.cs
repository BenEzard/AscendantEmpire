namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// A group's step onto one of the tiles around it.
/// </summary>
public interface IBattleMapStep
{
    int X { get; }
    int Y { get; }

    /// <summary>The most any Unit of the group would pay, or null when the step would be refused.</summary>
    decimal? Cost { get; }

    /// <summary>Whether the tile cannot be entered at all, as opposed to costing more movement than is left.</summary>
    bool IsBlocked { get; }

    /// <summary>Whether the tile is blocked by the movement rules, rather than by another Force or the edge of the battlefield.</summary>
    bool IsClosedByTerrain { get; }

    /// <summary>Why the step would be refused, in the words the step itself uses. Empty when it would not be.</summary>
    IReadOnlyCollection<string> Refusals { get; }

    /// <summary>Which Units of the group cannot be split off onto the tile, and why. A split costs more than the step alone.</summary>
    IReadOnlyCollection<IBattleMapEntryRefusal> EntryRefusals { get; }
}
