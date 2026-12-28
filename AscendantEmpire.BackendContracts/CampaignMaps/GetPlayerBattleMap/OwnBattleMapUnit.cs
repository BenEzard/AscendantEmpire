using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record OwnBattleMapUnit : BattleMapUnit, IOwnBattleMapUnit
{
    public int? CommandId { get; init; }
    public int? BattleGroupNumber { get; init; }
}
