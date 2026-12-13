using AscendantEmpire.Application.Features.ForceOrders.Activities;
using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

/// <summary>
/// Offers a Force the button that cancels whatever it is engaged in.
/// </summary>
/// <remarks>
/// Hidden from a Force with no activity underway, and otherwise always available. What it is called and what it costs belong to the <see cref="IForceActivity"/>.
/// </remarks>
internal sealed class CancelActivityStrategy(IEnumerable<IForceActivity> activities) : IForceActionStrategy
{
    public ForceActionType ActionType => ForceActionType.CancelActivity;

    public string Label => "Cancel Activity";

    public bool IsOfferedWhileBuilding => true;

    public ForceActionAvailability? Evaluate(ForceActionContext context)
    {
        return FindActivity(context) is null ? null : ForceActionAvailability.Available();
    }

    public string LabelFor(ForceActionContext context)
    {
        return FindActivity(context)?.CancelLabel ?? Label;
    }

    public string? ConfirmationFor(ForceActionContext context)
    {
        return FindActivity(context)?.DescribeLoss(context.SelectedForce);
    }

    private IForceActivity? FindActivity(ForceActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return activities.FirstOrDefault(activity => activity.IsUnderway(context.SelectedForce));
    }
}
