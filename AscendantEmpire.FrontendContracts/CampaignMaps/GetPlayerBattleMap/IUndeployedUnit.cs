using AscendantEmpire.Domain.Enums.Battle;

namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// One of the Player's own Units that is in the Battle but has not been put on the map yet.
/// </summary>
public interface IUndeployedUnit
{
    int Id { get; }

    /// <summary>The part of the map the Unit may be deployed in.</summary>
    BattleDeploymentArea DeploymentArea { get; }

    int UnitTemplateId { get; }
    int HealthyTroops { get; }
    int InjuredTroops { get; }
    int InitialStrength { get; }
}
