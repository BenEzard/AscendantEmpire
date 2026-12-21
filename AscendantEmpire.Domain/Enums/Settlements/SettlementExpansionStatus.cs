namespace AscendantEmpire.Domain.Enums.Settlements;

/// <summary>
/// How fully a numbered tile of a Settlement's expansion order was staffed at the last harvest.
/// </summary>
/// <remarks>
/// <para>
/// Written by the harvest from the workers it placed on the tile, and only shown otherwise: what is drawn off a tile follows its workers, not this. See "Labour" in
/// <c>docs/design/settlements.md</c>.
/// </para>
/// <para>Values are assigned explicitly and must never be renumbered: they are persisted on every expansion row.</para>
/// </remarks>
public enum SettlementExpansionStatus
{
    /// <summary>No workers: picked by the player and still to be expanded to, or left unworked for want of people.</summary>
    Planned = 1,

    /// <summary>Worked by as many people as its labour requirement asks for.</summary>
    Harvested = 2,

    /// <summary>Worked, but by fewer people than its labour requirement asks for, so it yields that share of its full yield.</summary>
    PartiallyHarvested = 3,
}
