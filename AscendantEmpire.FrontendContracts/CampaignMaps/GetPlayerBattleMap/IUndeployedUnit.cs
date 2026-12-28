using AscendantEmpire.Domain.Enums.Battle;

namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// One of the Player's own Units, or a piece of a divided one, that is in the Battle but has not been put on the map yet.
/// </summary>
/// <remarks>Its size and troops are the piece's own.</remarks>
public interface IUndeployedUnit
{
    /// <summary>The id of the Unit or piece in this Battle.</summary>
    int Id { get; }

    /// <summary>The Unit itself, the same for each of its pieces.</summary>
    int UnitInstanceId { get; }

    /// <summary>The part of the map the Unit may be deployed in.</summary>
    BattleDeploymentArea DeploymentArea { get; }

    int? CommandId { get; }

    /// <summary>The Player's own name for its Command, or null when it has none.</summary>
    string? CommandName { get; }

    /// <summary>Which group of its divided Command or Unit it is in, or null when it is with the part that was not separated.</summary>
    int? BattleGroupNumber { get; }

    int UnitTemplateId { get; }
    int HealthyTroops { get; }
    int InjuredTroops { get; }
    int InitialStrength { get; }
}
