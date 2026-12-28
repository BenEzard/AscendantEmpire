using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

/// <summary>
/// Decides whether a Force can be divided into two or more smaller Forces.
/// </summary>
/// <remarks>
/// <para>
/// A Command of several Units can always be divided between them. A Unit on its own depends on its organisation: an unled one needs enough troops for two
/// whole base groups, and a commissioned one needs formations under its commander to cut. A commissioned Unit that is a single formation has the action
/// hidden rather than disabled, because nothing the Player does this Turn will change it.
/// </para>
/// <para>Splitting costs every Unit in the Force its entire turn, so none may have moved, and none may be in battle.</para>
/// </remarks>
internal sealed class SplitForceStrategy : IForceActionStrategy
{
    public ForceActionType ActionType => ForceActionType.SplitForce;

    public string Label => "Split Force";

    public ForceActionAvailability? Evaluate(ForceActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ForceActionForce force = context.SelectedForce;
        bool isInLargerCommand = force.CommandId is int commandId && context.OtherForcesOnTile.Any(other => other.CommandId == commandId);

        List<string> reasons = [];

        if (isInLargerCommand == false)
        {
            if (force.Organisation is not ForceActionOrganisation organisation)
            {
                return null;
            }

            if (organisation.IsUnled == false && UnitDivisionRules.HasSeveralFormations(force.InitialStrength, organisation.TierSizes) == false)
            {
                return null;
            }

            // An unled tag is authored with its base and max sizes together, and tag-save time enforces that.
            // Reaching here without them is a configuration error, so say so plainly instead of quietly letting the size guardrail through — the same stance UnledSpawnRules takes.
            if (organisation.IsUnled && organisation.UnledBaseSize is not > 0)
            {
                return ForceActionAvailability.Blocked([$"Organisation '{organisation.DisplayName}' is Unled but has no authored base size, so its forces cannot be split."]);
            }

            // The minimum lives with the rules the write path enforces, so the button cannot offer a split those rules then refuse.
            if (organisation.IsUnled && force.TotalStrength < organisation.UnledBaseSize * UnledSplitRules.MINIMUM_DIVISIONS)
            {
                reasons.Add($"{force.DisplayName} is too small to split.");
            }
        }

        if (force.IsInBattle)
        {
            reasons.Add($"{force.DisplayName} is in battle.");
        }

        // Splitting consumes the whole turn, so it needs a Force that has not yet spent any of its movement — not merely one with some left.
        if (!force.HasFullMovement)
        {
            reasons.Add($"{force.DisplayName} has already moved this turn. Splitting requires a full turn.");
        }

        return ForceActionAvailability.Blocked(reasons);
    }
}
