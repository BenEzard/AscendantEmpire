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
/// that can still move is raised by both.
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

        IReadOnlySet<int> perilForceIds = await forcePerilReader.GetForcesInPerilAsync(db, actionContext.GameId, actionContext.PlayerId, cancellationToken);

        if (perilForceIds.Count == 0)
        {
            return [];
        }

        var forces = await db.UnitInstances
            .Where(force => perilForceIds.Contains(force.Id))
            .OrderBy(force => force.Id)
            .Select(force => new
            {
                force.Id,
                force.UnitTemplateId,
                force.HealthyCount,
                force.InjuredCount,
                force.InitialStrength,
                Coord = new Coord(force.CampaignMap.XCoord, force.CampaignMap.YCoord)
            })
            .ToListAsync(cancellationToken);

        return [.. forces.Select(force => new PossibleAction
        {
            Category = InformationCategory.Military,
            Type = PossibleActionType.ForceInPeril,
            Description = "Starvation imminent.",
            IsHighPriority = true,
            Id = force.Id,
            Coord = force.Coord,
            RecordTypeId = (int)RecordType.Unit,
            UnitTemplateId = force.UnitTemplateId,
            HealthyCount = force.HealthyCount,
            InjuredCount = force.InjuredCount,
            InitialStrength = force.InitialStrength
        })];
    }
}
