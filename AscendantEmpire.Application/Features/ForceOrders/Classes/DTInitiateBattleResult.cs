using AscendantEmpire.FrontendContracts.ForceOrders.InitiateBattle;

namespace AscendantEmpire.Application.Features.ForceOrders.Classes;

/// <inheritdoc cref="IInitiateBattleResult"/>
public class DTInitiateBattleResult : IInitiateBattleResult
{
    public int BattleId { get; set; }
    public int CampaignMapTileId { get; set; }
}
