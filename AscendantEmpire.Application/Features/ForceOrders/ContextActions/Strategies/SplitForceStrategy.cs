using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

/// <summary>
/// Decides whether a Force can be divided into two or more smaller Forces.
/// </summary>
/// <remarks>
/// <para>
/// A Command of several Units can be divided between them. A Unit on its own depends on its organisation: an unled one needs enough troops for two
/// whole base groups, and a commissioned one needs several formations to cut. A commissioned Unit that is a single formation has the action
/// hidden rather than disabled, because nothing the Player does this Turn will change it.
/// </para>
/// <para>Commissioned troops also need a junior officer to leave with. Without one the action is disabled, so the Player learns what a higher rank would bring.</para>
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
        ForceActionForce[] commandUnits = [force, .. context.OtherForcesOnTile.Where(other => other.CommandId == force.CommandId)];

        List<string> reasons = [];

        if (commandUnits.Length == 1)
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

        if (CanEveryGroupBeLed(context.CommandOfficers, commandUnits) == false)
        {
            reasons.Add("This force has no junior officer who can lead a second one.");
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

    /// <summary>Whether some split leaves every group with commissioned Units an officer.</summary>
    /// <remarks>
    /// The commander can lead whatever is left behind, so it is enough that unled troops can leave, or that a junior officer can lead the smallest part that can be cut off.
    /// </remarks>
    private static bool CanEveryGroupBeLed(IReadOnlyCollection<ForceActionOfficer> officers, ForceActionForce[] commandUnits)
    {
        if (commandUnits.Any(unit => unit.Organisation is { IsUnled: true }))
        {
            // Any soldiers staying behind still need their commander, whom a Command made before officers existed does not have.
            return officers.Count > 0 || commandUnits.All(unit => unit.Organisation is { IsUnled: true });
        }

        int? smallestPart = commandUnits.Min(unit =>
        {
            IReadOnlyCollection<int> tierSizes = unit.Organisation?.TierSizes ?? [];

            if (UnitDivisionRules.HasSeveralFormations(unit.InitialStrength, tierSizes))
            {
                return tierSizes.Min();
            }

            return commandUnits.Length > 1 ? unit.InitialStrength : (int?)null;
        });

        return smallestPart is int troops && officers.Any(officer => officer.IsCommander == false && CommandTroopLimits.IsWithinLimit(troops, officer.MaxSoldiers));
    }
}
