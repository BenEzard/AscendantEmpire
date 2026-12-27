using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions.Checks;

/// <summary>
/// Gets any Forces belonging to the Player that still have movement points remaining on the Campaign Map.
/// </summary>
internal sealed class CampaignRemainingMovementCheck(
    IDbContextFactory<AscendantEmpireContext> dbFactory) : IPossibleActionCheck
{
    public string CheckName => "Campaign Force Remaining Movement";
    public int ExecutionOrder => (int)EndTurnPossibleActionOrder.ForcesWithRemainingCampaignMovements;

    public async Task<IReadOnlyList<PossibleAction>> EvaluateAsync(
        PossibleActionContext actionContext,
        CancellationToken cancellationToken)
    {
        await using AscendantEmpireContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Find Forces with remaining movement on the Campaign Map
        var idleForces = await db.UnitInstances
            .Where(t => t.GameId == actionContext.GameId)
            .Where(t => t.PlayerId == actionContext.PlayerId)
            .Where(t => t.BattleMapTileId == null)
            .Where(t => t.HealthyCount + t.InjuredCount > 0)
            // A builder already has its orders until its Structure is finished.
            .Where(t => t.BuildingStructureInstanceId == null)
            // A Command cannot move yet, so its Units would be listed every Turn.
            .Where(t => t.CommandId == null)
            // Strictly positive, and no threshold beyond that. A Force holding any movement at all may enter a tile, whatever the tile costs, so any
            // movement at all might be enough to go somewhere — while a Force sitting on zero, or in debt after crossing expensive ground, certainly
            // cannot. This is still a first filter: it says the Force *has* movement, not that anywhere is open to it.
            .Where(t => t.CampaignMovementRemaining > 0)
            .Select(t => new
            {
                t.Id,
                t.UnitTemplateId,
                TemplateName = t.UnitTemplate.Compiled!.DisplayName,
                t.CampaignMovementRemaining,
                t.UnitTemplate.Compiled!.CampaignMovementPoints,
                t.HealthyCount,
                t.InjuredCount,
                t.InitialStrength,
                Coord = new Coord(t.CampaignMap.XCoord, t.CampaignMap.YCoord),
            })
            .ToListAsync(cancellationToken);

        // TODO: Analyse the idle Forces and surrounding radius to see if any of them can actually move anywhere.

        return [.. idleForces.Select(t =>
            new PossibleAction
            {
                Category = InformationCategory.Military,
                Type = PossibleActionType.ForceNeedsOrders,
                Description = ForceMovementDescription.Describe(t.TemplateName, t.CampaignMovementRemaining, t.CampaignMovementPoints),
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
