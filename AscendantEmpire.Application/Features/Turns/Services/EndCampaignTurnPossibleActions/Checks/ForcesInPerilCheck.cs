using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions.Checks;

/// <summary>
/// Raises every Force of the Player's that the end of this Turn will wipe out, as found by <see cref="IForcePerilReader"/>.
/// </summary>
/// <remarks>
/// Raised whether or not the Force has movement left or is building, unlike the movement checks, because the warning is about the Force and not its orders. A Force in peril
/// that can still move is raised by both. A Command is raised once, with the strength of only its Units in peril.
/// </remarks>
internal sealed class ForcesInPerilCheck(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IForcePerilReader forcePerilReader) : IPossibleActionCheck
{
    public string CheckName => "Forces In Peril";
    public int ExecutionOrder => (int)EndTurnPossibleActionOrder.ForcesInPeril;

    public async Task<IReadOnlyList<PossibleAction>> EvaluateAsync(PossibleActionContext actionContext, CancellationToken cancellationToken)
    {
        await using AscendantEmpireContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        IReadOnlySet<int> perilUnitIds = await forcePerilReader.GetForcesInPerilAsync(db, actionContext.GameId, actionContext.PlayerId, cancellationToken);

        if (perilUnitIds.Count == 0)
        {
            return [];
        }

        var units = await db.UnitInstances
            .Where(unit => perilUnitIds.Contains(unit.Id))
            .OrderBy(unit => unit.Id)
            .Select(unit => new
            {
                unit.CommandId,
                unit.UnitTemplateId,
                unit.HealthyCount,
                unit.InjuredCount,
                unit.InitialStrength,
                Coord = new Coord(unit.CampaignMap.XCoord, unit.CampaignMap.YCoord)
            })
            .ToListAsync(cancellationToken);

        return [.. units.GroupBy(unit => unit.CommandId).Select(force =>
        {
            var largest = force.MaxBy(unit => unit.HealthyCount + unit.InjuredCount)!;

            return new PossibleAction
            {
                Category = InformationCategory.Military,
                Type = PossibleActionType.ForceInPeril,
                Description = "Starvation imminent.",
                IsHighPriority = true,
                Id = force.Key,
                Coord = largest.Coord,
                RecordTypeId = (int)RecordType.Command,
                UnitTemplateId = largest.UnitTemplateId,
                HealthyCount = force.Sum(unit => unit.HealthyCount),
                InjuredCount = force.Sum(unit => unit.InjuredCount),
                InitialStrength = force.Sum(unit => unit.InitialStrength)
            };
        })];
    }
}
