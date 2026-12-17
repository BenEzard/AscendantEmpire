using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;

/// <summary>
/// Rolls every coalition for the enemy Forces in its Sight at the start of the Round, and clears those that have left it.
/// </summary>
/// <remarks>
/// <para>
/// The orchestration only: the pass is <see cref="ISpottingService.ReconcileRoundAsync"/>, and this saves what it wrote. Game-scoped, since the start of a
/// Round is inside nobody's Turn. See "Spotting" in <c>docs/design/campaign-map/vision.md</c>.
/// </para>
/// <para>
/// Safe to re-run: every roll is seeded, and a Force already spotted is never rolled for again, so a retried Round writes nothing new.
/// </para>
/// </remarks>
internal class ReconcileSpottedForces(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ISpottingService spottingService,
    ILogger<ReconcileSpottedForces> logger) : IStartCampaignRoundProcess
{
    public string ItemName => "Reconcile Spotted Forces";

    public int ExecutionOrder => (int)StartCampaignRoundProcessOrder.ReconcileSpottedForces;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        ArgumentNullException.ThrowIfNull(context);

        await using AscendantEmpireContext db = await dbFactory.CreateDbContextAsync();

        ServiceResultBase result = await spottingService.ReconcileRoundAsync(db, context.GameId, context.CurrentRoundNumber);

        if (result.HasSucceeded == false)
        {
            string error = $"Spotted Forces could not be reconciled for Round {context.CurrentRoundNumber} of Game Id {context.GameId}. Errors: {string.Join("; ", result.Errors)}";
            logger.LogWarning("Spotted Forces could not be reconciled for Round {RoundNumber} of Game Id {GameId}. Errors: {Errors}", context.CurrentRoundNumber, context.GameId, string.Join("; ", result.Errors));

            return error;
        }

        await db.SaveChangesAsync();

        return string.Empty;
    }
}
