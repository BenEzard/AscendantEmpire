namespace AscendantEmpire.Domain.Enums.Settlements;

/// <summary>
/// Whether a numbered tile of a Settlement's expansion order is being harvested yet, or is still to be expanded to.
/// </summary>
/// <remarks>
/// <para>
/// Stored and shown only: the harvest takes the whole territory whatever this says, until population growth is built and advances tiles from
/// <see cref="Planned"/> to <see cref="Harvested"/> in order. See "Expansion order" in <c>docs/design/settlements.md</c>.
/// </para>
/// <para>Values are assigned explicitly and must never be renumbered: they are persisted on every expansion row.</para>
/// </remarks>
public enum SettlementExpansionStatus
{
    /// <summary>Picked by the player, and still to be expanded to.</summary>
    Planned = 1,

    /// <summary>Worked by the Settlement. Its own tile is harvested from the moment it is complete.</summary>
    Harvested = 2,
}
