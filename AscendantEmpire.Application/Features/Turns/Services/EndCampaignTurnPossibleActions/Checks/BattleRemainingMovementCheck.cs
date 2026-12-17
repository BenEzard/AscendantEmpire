using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions.Checks;

/// <summary>
/// Gets any Forces belonging to the Player that still have movement points remaining in active Battles.
/// </summary>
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

        var idleBattleForces = await db.UnitInstances
            .Where(t => t.GameId == actionContext.GameId)
            .Where(t => t.PlayerId == actionContext.PlayerId)
            .Where(t => t.BattleMapTileId != null)
            .Where(t => t.HealthyCount + t.InjuredCount > 0)
            // Movement on a Battle Map always costs 1 MP, which is one whole Scale 1,000 unit of the raw fixed-point value stored on the Force.
            //
            // TODO: Nothing spends or replenishes BattleMovementRemaining yet — it is granted once, when the Unit is fielded.
            //       Until the battle turn pipeline exists to refresh it, this check reports every Force standing on a Battle Map as still having movement, for as long as the Battle lasts.
            .Where(t => t.BattleMovementRemaining >= ScaledAmount.Scale)
            .Select(t => new
            {
                t.Id,
                t.UnitTemplateId,
                TemplateName = t.UnitTemplate.Compiled!.DisplayName,
                t.BattleMovementRemaining,
                t.UnitTemplate.Compiled!.BattlefieldMovementPoints,
                t.HealthyCount,
                t.InjuredCount,
                t.InitialStrength,
                Coord = new Coord(t.CampaignMap.XCoord, t.CampaignMap.YCoord),
            })
            .ToListAsync(cancellationToken);

        return [.. idleBattleForces.Select(t =>
            new PossibleAction
            {
                Category = InformationCategory.Military,
                Type = PossibleActionType.ForceNeedsOrders,
                Description = ForceMovementDescription.Describe(t.TemplateName, t.BattleMovementRemaining, t.BattlefieldMovementPoints),
                Id = t.Id,
                Coord = t.Coord,
                RecordTypeId = (int)RecordType.Unit, // TODO: Determine whether this is a Unit or a Command
                UnitTemplateId = t.UnitTemplateId,
                HealthyCount = t.HealthyCount,
                InjuredCount = t.InjuredCount,
                InitialStrength = t.InitialStrength
            })];
    }
}