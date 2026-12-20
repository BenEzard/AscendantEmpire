using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

/// <summary>
/// Offers a Force the button that introduces its Player to the peoples nearby.
/// </summary>
/// <remarks>
/// Hidden, never greyed out, while nobody new is in reach: a disabled button would tell the Player there is somebody to find. Movement is not asked about, since talking costs none.
/// </remarks>
internal sealed class MakeContactStrategy : IForceActionStrategy
{
    public ForceActionType ActionType => ForceActionType.MakeContact;

    public string Label => "Make Contact";

    public bool IsOfferedWhileBuilding => true;

    public ForceActionAvailability? Evaluate(ForceActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.CanMakeContact && !context.SelectedForce.IsInBattle ? ForceActionAvailability.Available() : null;
    }
}
