namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// Why one Unit of a group cannot be split off onto a tile.
/// </summary>
public interface IBattleMapEntryRefusal
{
    /// <summary>The Unit or piece, by its id in this battle.</summary>
    int BattleUnitId { get; }

    string Reason { get; }
}
