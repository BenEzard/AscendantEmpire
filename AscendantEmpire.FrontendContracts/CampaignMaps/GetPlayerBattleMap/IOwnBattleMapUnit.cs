namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// One of the Player's own Units, which also says which Command it belongs to.
/// </summary>
public interface IOwnBattleMapUnit : IBattleMapUnit
{
    int? CommandId { get; }
}
