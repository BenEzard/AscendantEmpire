namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// A Unit standing on a battle map, described as fully as a spotted Force on the campaign map and no further.
/// </summary>
public interface IBattleMapUnit
{
    int Id { get; }
    int X { get; }
    int Y { get; }
    int OwnerPlayerId { get; }
    int UnitTemplateId { get; }
    int HealthyTroops { get; }
    int InjuredTroops { get; }
    int InitialStrength { get; }
}
