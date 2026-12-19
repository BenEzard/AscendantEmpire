using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

/// <summary>
/// Offers a Force the button that attacks the enemies sharing its tile.
/// </summary>
/// <remarks>
/// Hidden, never greyed out, while no enemy there has been spotted: a disabled button would tell the Player somebody is hiding. Movement is not asked about, since the Force attacks where it stands.
/// </remarks>
internal sealed class InitiateBattleStrategy : IForceActionStrategy
{
    public ForceActionType ActionType => ForceActionType.InitiateBattle;

    public string Label => "Initiate Battle";

    public ForceActionAvailability? Evaluate(ForceActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.SelectedForce.IsInBattle || !context.HasSpottedEnemyOnTile)
        {
            return null;
        }

        return context.IsBattleUnderWayOnTile
            ? ForceActionAvailability.Blocked(["A battle is already under way here."])
            : ForceActionAvailability.Available();
    }
}
