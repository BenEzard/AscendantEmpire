using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;

/// <inheritdoc cref="IForcesWithOrdersReader" />
/// <remarks>
/// A Force that opened its Turn with movement and has since spent it is not listed: it is finished for the Turn rather than recovering.
/// </remarks>
internal sealed class ForcesWithOrdersReader(IDbContextFactory<AscendantEmpireContext> dbFactory) : IForcesWithOrdersReader
{
    private const string _BUILDING_SETTLEMENT = "Building Settlement";
    private const string _NO_MOVEMENT_POINTS = "No movement points";

    public async Task<IReadOnlyList<PossibleAction>> GetForcesWithOrdersAsync(int gameId, int playerId, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext db = await dbFactory.CreateDbContextAsync(cancelToken);

        var units = await db.UnitInstances
            .Where(unit => unit.GameId == gameId)
            .Where(unit => unit.PlayerId == playerId)
            .Where(unit => unit.BattleId == null)
            .Where(unit => unit.HealthyCount + unit.InjuredCount > 0)
            .Select(unit => new
            {
                unit.Id,
                unit.CommandId,
                CommandName = unit.Command!.Name,
                unit.UnitTemplateId,
                TemplateName = unit.UnitTemplate.Compiled!.DisplayName,
                unit.UnitTemplate.Compiled!.OrganisationTag!.LeadershipModel,
                unit.HealthyCount,
                unit.InjuredCount,
                unit.InitialStrength,
                Coord = new Coord(unit.CampaignMap.XCoord, unit.CampaignMap.YCoord),
                IsBuilding = unit.BuildingStructureInstanceId != null,
                IsRecovering = unit.CampaignMovementRemaining <= 0 && unit.CampaignMovementAtTurnStart <= 0
            })
            .ToListAsync(cancelToken);

        // One Unit is enough to hold its whole Command, which steps only while all of its Units can.
        return [.. units
            .GroupBy(unit => ForceKey.Of(unit.Id, unit.CommandId))
            .Where(force => force.Any(unit => unit.IsBuilding || unit.IsRecovering))
            .Select(force =>
            {
                var strongest = force.MaxBy(unit => unit.HealthyCount)!;

                return new PossibleAction
                {
                    Category = InformationCategory.Military,
                    Type = PossibleActionType.ForceHasOrders,
                    Description = ForceNaming.Describe(strongest.CommandName, force.Count(), strongest.TemplateName, strongest.LeadershipModel),
                    Detail = force.Any(unit => unit.IsBuilding) ? _BUILDING_SETTLEMENT : _NO_MOVEMENT_POINTS,
                    Id = force.Key.Id,
                    Coord = strongest.Coord,
                    RecordTypeId = (int)force.Key.Kind,
                    UnitTemplateId = strongest.UnitTemplateId,
                    HealthyCount = force.Sum(unit => unit.HealthyCount),
                    InjuredCount = force.Sum(unit => unit.InjuredCount),
                    InitialStrength = force.Sum(unit => unit.InitialStrength)
                };
            })];
    }
}
