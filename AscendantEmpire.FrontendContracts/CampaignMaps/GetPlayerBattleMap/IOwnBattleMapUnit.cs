namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// One of the Player's own Units, which also says which Command it belongs to.
/// </summary>
public interface IOwnBattleMapUnit : IBattleMapUnit
{
    int? CommandId { get; }

    /// <summary>Which group of its divided Command it is in, or null when it is with the rest of the Command.</summary>
    int? BattleGroupNumber { get; }
}
