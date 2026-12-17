namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;

/// <summary>
/// The order the start-of-Campaign-Round processes run in. Lower values run first.
/// </summary>
/// <inheritdoc cref="EndRound.EndCampaignRoundProcessOrder" path="/remarks"/>
internal enum StartCampaignRoundProcessOrder
{
    /// <summary>
    /// Spotting is settled first, so a Round's vision reflects where everybody stood when the last Round ended, before anything else moves or changes.
    /// </summary>
    ReconcileSpottedForces = 5000,

    /// <summary>
    /// Settlements draw from their territory before anybody moves: the tiles have just regrown at the end of the last Round, and a Round gathers its
    /// resources before anything is fed out of them.
    /// </summary>
    HarvestSettlementTerritory = 10000,
}
