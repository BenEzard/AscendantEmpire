namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// One of the Player's own Units, or a piece of a divided one, which also says which Unit and Command it belongs to.
/// </summary>
public interface IOwnBattleMapUnit : IBattleMapUnit
{
    /// <summary>The Unit itself, the same for each of its pieces.</summary>
    int UnitInstanceId { get; }

    int? CommandId { get; }

    /// <summary>Which group of its divided Command or Unit it is in, or null when it is with the part that was not separated.</summary>
    int? BattleGroupNumber { get; }
}
