using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;

using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;

/// <summary>
/// Rolls every coalition for the enemy Forces in its Sight at the start of the Round, clears those that have left it, and finds the
/// MapResources each Player now sees or works.
/// </summary>
/// <remarks>
/// <para>
/// The orchestration only: the passes are <see cref="ISpottingService.ReconcileRoundAsync"/> and
/// <see cref="IPlayerMapResourceDiscoveryService.DiscoverForRoundAsync"/>, which share one set of fields of view, and this saves what they wrote. Game-scoped, since the start of a
/// Round is inside nobody's Turn. See "Spotting" in <c>docs/design/campaign-map/vision.md</c>.
/// </para>
/// <para>
/// Safe to re-run: every roll is seeded, and a Force already spotted is never rolled for again, so a retried Round writes nothing new.
/// </para>
/// </remarks>
internal class ReconcileSpottedForces(
    ISpottingService spottingService,
    IPlayerMapResourceDiscoveryService mapResourceDiscoveryService,
    ILogger<ReconcileSpottedForces> logger) : IStartCampaignRoundProcess
{
    public string ItemName => "Reconcile Spotted Forces";

    public int ExecutionOrder => (int)StartCampaignRoundProcessOrder.ReconcileSpottedForces;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        ArgumentNullException.ThrowIfNull(context);

        AscendantEmpireContext db = context.SharedDbContext;

        ServiceResult<IReadOnlyCollection<ObserverFieldOfView>> result = await spottingService.ReconcileRoundAsync(db, context.GameId, context.CurrentRoundNumber);

        if (result.HasSucceeded == false)
        {
            string error = $"Spotted Forces could not be reconciled for Round {context.CurrentRoundNumber} of Game Id {context.GameId}. Errors: {string.Join("; ", result.Errors)}";
            logger.LogWarning("Spotted Forces could not be reconciled for Round {RoundNumber} of Game Id {GameId}. Errors: {Errors}", context.CurrentRoundNumber, context.GameId, string.Join("; ", result.Errors));

            return error;
        }

        await mapResourceDiscoveryService.DiscoverForRoundAsync(db, context.GameId, context.CurrentRoundNumber, result.SuccessValue!);

        await db.SaveChangesAsync();

        return string.Empty;
    }
}
