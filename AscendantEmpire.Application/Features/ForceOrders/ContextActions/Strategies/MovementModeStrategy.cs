using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

/// <summary>
/// Decides whether a Force can change its Movement Mode. Every Force has one, so the action is never hidden.
/// </summary>
/// <remarks>
/// A builder is blocked by <c>ForceContextActionService</c>, as it is for every order. Which modes can be chosen is for <c>GetMovementModeOptionsHandler</c>.
/// </remarks>
internal sealed class MovementModeStrategy : IForceActionStrategy
{
    public ForceActionType ActionType => ForceActionType.MovementMode;

    public string Label => "Movement Mode";

    public ForceActionAvailability? Evaluate(ForceActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return ForceActionAvailability.Blocked(context.SelectedForce.IsInBattle ? [$"{context.SelectedForce.DisplayName} is in battle."] : []);
    }
}
