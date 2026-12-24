using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions.Checks;

/// <summary>
/// Gets any Forces belonging to the Player that still have movement points remaining in Battles where it is currently their battle Turn.
/// </summary>
/// <remarks>
/// A Force in a Battle where somebody else holds the battle Turn cannot move, so it is not reported.
/// </remarks>
internal sealed class BattleRemainingMovementCheck(
    IDbContextFactory<AscendantEmpireContext> dbFactory) : IPossibleActionCheck
{
    public string CheckName => "Battle Force Remaining Movement";
    public int ExecutionOrder => (int)EndTurnPossibleActionOrder.ForcesWithRemainingBattleMovements;

    public async Task<IReadOnlyList<PossibleAction>> EvaluateAsync(
        PossibleActionContext actionContext,
        CancellationToken cancellationToken)
    {
        await using AscendantEmpireContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        return await BattleForceMovementQuery.GetAsync(db, actionContext.GameId, actionContext.PlayerId, battleId: null, cancellationToken);
    }
}
