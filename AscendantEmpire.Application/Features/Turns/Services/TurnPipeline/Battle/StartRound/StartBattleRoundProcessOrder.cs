namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartRound;

/// <summary>
/// The order the start-of-Battle-Round processes run in. Lower values run first.
/// </summary>
/// <inheritdoc cref="Campaign.EndTurn.EndCampaignTurnProcessOrder" path="/remarks"/>
internal enum StartBattleRoundProcessOrder
{
    /// <summary>Every Force on the Battle's map gets its battle movement back.</summary>
    ReplenishBattleMovement = 10_000,
}
