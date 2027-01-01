using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record UndeployedUnit : IUndeployedUnit
{
    public int Id { get; init; }
    public int UnitInstanceId { get; init; }
    public BattleDeploymentArea DeploymentArea { get; init; }
    public int? CommandId { get; init; }
    public required string ForceName { get; init; }
    public int? BattleGroupNumber { get; init; }
    public int UnitTemplateId { get; init; }
    public int HealthyTroops { get; init; }
    public int InjuredTroops { get; init; }
    public int InitialStrength { get; init; }
}
