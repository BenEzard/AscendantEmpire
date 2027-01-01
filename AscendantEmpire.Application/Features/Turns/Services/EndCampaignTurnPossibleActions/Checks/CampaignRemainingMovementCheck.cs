using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps;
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

        var units = await db.UnitInstances
            .Where(unit => unit.GameId == actionContext.GameId)
            .Where(unit => unit.PlayerId == actionContext.PlayerId)
            .Select(unit => new
            {
                unit.Id,
                unit.CommandId,
                CommandName = unit.Command!.Name,
                unit.UnitTemplateId,
                TemplateName = unit.UnitTemplate.Compiled!.DisplayName,
                unit.UnitTemplate.Compiled!.OrganisationTag!.LeadershipModel,
                unit.CampaignMovementRemaining,
                unit.UnitTemplate.Compiled!.CampaignMovementPoints,
                unit.HealthyCount,
                unit.InjuredCount,
                unit.InitialStrength,
                Coord = new Coord(unit.CampaignMap.XCoord, unit.CampaignMap.YCoord),
                // Strictly positive, and no threshold beyond that. A Force holding any movement at all may enter a tile, whatever the tile costs, so any
                // movement at all might be enough to go somewhere — while a Force sitting on zero, or in debt after crossing expensive ground, certainly
                // cannot. This is still a first filter: it says the Force *has* movement, not that anywhere is open to it.
                //
                // A builder already has its orders until its Structure is finished.
                CanStep = unit.CampaignMovementRemaining > 0
                    && unit.BattleId == null
                    && unit.BuildingStructureInstanceId == null
                    && unit.HealthyCount + unit.InjuredCount > 0
            })
            .ToListAsync(cancellationToken);

        // TODO: Analyse the idle Forces and surrounding radius to see if any of them can actually move anywhere.

        // A Command steps only while every one of its Units can.
        return [.. units
            .GroupBy(unit => ForceKey.Of(unit.Id, unit.CommandId))
            .Where(force => force.All(unit => unit.CanStep))
            .Select(force =>
            {
                var slowest = force.MinBy(unit => unit.CampaignMovementRemaining)!;
                var strongest = force.MaxBy(unit => unit.HealthyCount)!;
                string name = ForceNaming.Describe(slowest.CommandName, force.Count(), slowest.TemplateName, slowest.LeadershipModel);

                return new PossibleAction
                {
                    Category = InformationCategory.Military,
                    Type = PossibleActionType.ForceNeedsOrders,
                    Description = ForceMovementDescription.Describe(name, slowest.CampaignMovementRemaining, slowest.CampaignMovementPoints),
                    Id = force.Key.Id,
                    Coord = slowest.Coord,
                    RecordTypeId = (int)force.Key.Kind,
                    UnitTemplateId = strongest.UnitTemplateId,
                    HealthyCount = force.Sum(unit => unit.HealthyCount),
                    InjuredCount = force.Sum(unit => unit.InjuredCount),
                    InitialStrength = force.Sum(unit => unit.InitialStrength)
                };
            })];
    }
}
