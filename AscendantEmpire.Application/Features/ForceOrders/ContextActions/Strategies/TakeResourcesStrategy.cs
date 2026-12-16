using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

/// <summary>
/// Decides whether a Force can manage cargo on the tile it stands on: take from a MapResource there, drop what it carries, or exchange goods with the other
/// Forces beside it.
/// </summary>
/// <remarks>
/// <para>
/// What is takeable is the context builder's answer, not this strategy's: whether an instance holds a quantity of its own, whether the Player has
/// discovered it, whether its type needs researching first and whether any of its yields survives their switches are all database questions, and a strategy
/// must never ask one. By the time a resource reaches <see cref="ForceActionContext.TakeableMapResourcesOnTile"/> it is takeable, so all that is left here
/// is whether there is any cargo to manage and whether this Force is in a fit state to manage it.
/// </para>
/// <para>
/// <b>What is moved is not decided here.</b> The button always opens the dialog, which plans the whole selection at once; the button can only say whether an
/// order is possible.
/// </para>
/// </remarks>
internal sealed class TakeResourcesStrategy : IForceActionStrategy
{
    public ForceActionType ActionType => ForceActionType.TakeResources;

    public string Label => "Manage Cargo";

    public ForceActionAvailability? Evaluate(ForceActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ForceActionForce force = context.SelectedForce;

        // Structural: a Force fighting a battle is not foraging through it, and the same tile is what refuses it a campaign step.
        if (force.IsInBattle)
        {
            return null;
        }

        // Structural too, and the reason the button is not simply greyed out everywhere: most tiles hold nothing takeable, no pile and no one carrying anything, and a
        // toolbar that explained that on every one of them would be a wall of disabled buttons. Cargo anywhere in the selection counts, because an empty Force
        // is exactly the one goods are handed to; cargo on an unselected tile-mate does not, since the dialog only plans the selection.
        if (context.TakeableMapResourcesOnTile.Count == 0
            && context.TileAssetsOnTile.Count == 0
            && !IsCarryingCargo(force)
            && !context.OtherSelectedForcesOnTile.Any(IsCarryingCargo))
        {
            return null;
        }

        List<string> reasons = [];

        // The wounded carry nothing, so a Force of nothing but casualties has no one to load up - see TakeResourcesRules.
        if (force.HealthyCount <= 0)
        {
            reasons.Add($"{force.DisplayName} has no healthy individuals to carry anything.");
        }

        // A full Turn, not merely some movement left: loading, unloading and exchanging are the Force's whole Turn, the way a split is. Note what this does and
        // does not prove - unspent movement carries forward since F-14, so a Force at or above its allowance may still have moved. See ForceActionForce.HasFullMovement.
        if (!force.HasFullMovement)
        {
            reasons.Add($"{force.DisplayName} has already moved this turn. Managing cargo costs a full turn.");
        }

        // Blocked with no reasons falls back to Available, so a clean pass needs no separate branch.
        return ForceActionAvailability.Blocked(reasons);
    }

    // Weight rather than a count of stacks, since weight is what the context already carries; every carryable Asset has one.
    private static bool IsCarryingCargo(ForceActionForce force)
    {
        return force.CarriedWeightRaw > 0;
    }
}
