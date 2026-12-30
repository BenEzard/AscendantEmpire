namespace AscendantEmpire.Domain.Enums.Settlements;

/// <summary>
/// Who chose a tile of a Settlement's territory to be worked, or that it must not be.
/// </summary>
/// <remarks>Values are assigned explicitly and must never be renumbered: they are persisted on every expansion row.</remarks>
public enum SettlementTileSelection
{
    /// <summary>Chosen by the player. Worked first, in the player's order, and never moved by the game.</summary>
    Player = 1,

    /// <summary>Chosen by the game. Worked after the player's tiles.</summary>
    Auto = 2,

    /// <summary>Never worked, even if workers are left spare. Holds no order number.</summary>
    Excluded = 3,
}
