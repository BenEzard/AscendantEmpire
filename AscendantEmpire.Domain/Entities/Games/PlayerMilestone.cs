using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Games;

namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// Something a Player achieved, and the Round they achieved it in.
/// </summary>
/// <remarks>
/// <para>
/// Keyed on the Player and the milestone, so each is reached at most once and never moves, whatever becomes of the Settlement behind it.
/// </para>
/// <para>
/// It records the event only. Whatever follows from it, and for how long, is worked out from <see cref="ReachedOnRound"/> by the feature that reads it, so
/// nothing here counts down.
/// </para>
/// </remarks>
public sealed class PlayerMilestone
{
    public int PlayerId { get; set; }

    public PlayerMilestoneType MilestoneType { get; set; }

    public int ReachedOnRound { get; set; }

    /// <summary>
    /// The Settlement the milestone was reached with, or null for one that has none.
    /// </summary>
    public int? SettlementId { get; set; }

    public Player Player { get; set; } = null!;

    public Settlement? Settlement { get; set; }
}
