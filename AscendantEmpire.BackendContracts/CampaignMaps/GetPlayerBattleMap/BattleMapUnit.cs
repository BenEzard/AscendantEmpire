using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record BattleMapUnit : IBattleMapUnit
{
    public int Id { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
    public int OwnerPlayerId { get; init; }
    public int UnitTemplateId { get; init; }
    public int HealthyTroops { get; init; }
    public int InjuredTroops { get; init; }
    public int InitialStrength { get; init; }
}
