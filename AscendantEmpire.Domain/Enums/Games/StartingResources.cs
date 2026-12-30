namespace AscendantEmpire.Domain.Enums.Games;

/// <summary>
/// How much each Player's starting Settler is carrying when a game opens.
/// </summary>
/// <remarks>
/// <para>
/// Chosen once at game creation and read once, while the starting Forces are being placed. The amount is a multiple of the Settler's own size - its unled
/// organisation tag's authored default - rather than a figure fixed against each member here, so a Settler party that is re-sized in the catalogue carries a
/// proportionate load without this enum changing.
/// </para>
/// <para>
/// <see cref="None"/> is zero deliberately: it is the absence of a head start.
/// </para>
/// </remarks>
public enum StartingResources
{
    /// <summary>No starting stock at all. The Settler is given no cargo bank.</summary>
    None = 0,

    /// <summary>Forage equal to the Settler's own size.</summary>
    Low = 1,

    /// <summary>Forage equal to twice the Settler's size.</summary>
    Medium = 2,

    /// <summary>Forage equal to three times the Settler's size, which is all it can carry.</summary>
    High = 3
}
