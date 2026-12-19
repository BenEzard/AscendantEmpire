namespace AscendantEmpire.FrontendContracts.ForceOrders.InitiateBattle;

/// <summary>
/// The battle an attack started.
/// </summary>
public interface IInitiateBattleResult
{
    int BattleId { get; }

    /// <summary>The campaign map tile the battle is fought over.</summary>
    int CampaignMapTileId { get; }
}
