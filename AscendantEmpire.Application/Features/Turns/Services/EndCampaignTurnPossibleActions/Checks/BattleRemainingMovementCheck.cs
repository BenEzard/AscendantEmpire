using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions.Checks;

/// <summary>
/// Gets any Battles where it is currently the Player's battle Turn and their Units still have movement points remaining.
/// </summary>
/// <remarks>
/// A Unit in a Battle where somebody else holds the battle Turn cannot move, so it is not counted.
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

        return await BattleForceMovementQuery.GetByBattleAsync(db, actionContext.GameId, actionContext.PlayerId, cancellationToken);
    }
}
