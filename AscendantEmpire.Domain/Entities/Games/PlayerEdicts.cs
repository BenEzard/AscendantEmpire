using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// A Player's standing empire-wide orders, as set on the Domestic Advisor's Edicts page.
/// </summary>
/// <remarks>
/// One row per Player, written only when they save one, so no row means every edict at its default. Later edicts become columns here. The rations of the
/// people a Player holds are keyed per status and nationality, so they are <c>PlayerPopulationRation</c> rows rather than columns.
/// </remarks>
public sealed class PlayerEdicts
{
    public int PlayerId { get; set; }

    /// <summary>
    /// The ration every one of the Player's Forces is fed.
    /// </summary>
    public Ration ForceRation { get; set; } = Ration.Full;

    public Player Player { get; set; } = null!;
}
