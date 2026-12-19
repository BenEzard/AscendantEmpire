namespace AscendantEmpire.BackendContracts.ForceOrders.InitiateBattle;

/// <summary>
/// The battle an attack started, as the handler returns it.
/// </summary>
public record InitiateBattleResult
{
    public required int BattleId { get; init; }
    public required int CampaignMapTileId { get; init; }
}
