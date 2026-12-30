using System.Diagnostics.CodeAnalysis;

using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.ForceOrders.Movement;

/// <summary>
/// The answer to a step on a battle map: either what it costs, or why it is refused.
/// </summary>
internal sealed record BattleStepOutcome
{
    private BattleStepOutcome(ScaledAmount? cost, MovementEntryRefusal? refusal)
    {
        Cost = cost;
        Refusal = refusal;
    }

    [MemberNotNullWhen(true, nameof(Cost))]
    [MemberNotNullWhen(false, nameof(Refusal))]
    public bool IsAllowed => Refusal is null;

    /// <summary>What the Unit pays, or null when the step is refused.</summary>
    public ScaledAmount? Cost { get; }

    /// <summary>Why the step is refused, or null when it is allowed.</summary>
    public MovementEntryRefusal? Refusal { get; }

    /// <summary>Whether the Unit could enter the tile, but has not the movement for it.</summary>
    public bool IsShortOfMovement { get; private init; }

    /// <summary>Whether too little of the Unit's movement is left, as opposed to it having none to begin with.</summary>
    public bool HasInsufficientRemaining { get; private init; }

    public static BattleStepOutcome Allow(ScaledAmount cost)
    {
        return new BattleStepOutcome(cost, refusal: null);
    }

    /// <param name="reason">The player-facing explanation, which does not name the Unit.</param>
    public static BattleStepOutcome Refuse(string reason)
    {
        return new BattleStepOutcome(cost: null, new MovementEntryRefusal(reason, IsRuleFault: false));
    }

    /// <summary>
    /// Refuses a step onto ground that is open to the Unit, because of the movement it has.
    /// </summary>
    /// <param name="reason">The player-facing explanation, which does not name the Unit.</param>
    public static BattleStepOutcome RefuseForMovement(string reason)
    {
        return Refuse(reason) with { IsShortOfMovement = true };
    }

    /// <summary>
    /// Refuses a step that costs more than the Unit has left.
    /// </summary>
    public static BattleStepOutcome RefuseForRemaining(ScaledAmount cost, ScaledAmount remaining)
    {
        return RefuseForMovement($"Insufficient movement points remain. Need: {cost}, Have: {remaining}") with { HasInsufficientRemaining = true };
    }

    /// <summary>
    /// Refuses a step the rules have no answer for, which is a bug rather than anything the Player did.
    /// </summary>
    public static BattleStepOutcome Fault(string reason)
    {
        return new BattleStepOutcome(cost: null, new MovementEntryRefusal(reason, IsRuleFault: true));
    }
}
