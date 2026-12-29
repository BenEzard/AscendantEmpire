using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record BattleMapEntryRefusal : IBattleMapEntryRefusal
{
    public int BattleUnitId { get; init; }
    public required string Reason { get; init; }
}
