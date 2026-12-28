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

    int? CommandId { get; }

    /// <summary>The Player's own name for its Command, or null when it has none.</summary>
    string? CommandName { get; }

    /// <summary>Which group of its divided Command it is in, or null when it is with the rest of the Command.</summary>
    int? BattleGroupNumber { get; }

    int UnitTemplateId { get; }
    int HealthyTroops { get; }
    int InjuredTroops { get; }
    int InitialStrength { get; }
}
