namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// A Unit standing on a battle map, described as fully as a spotted Force on the campaign map and no further.
/// </summary>
/// <remarks>Each piece of a divided Unit is listed on its own, with its own size and troops.</remarks>
public interface IBattleMapUnit
{
    /// <summary>The id of the Unit or piece in this Battle, which is not its Unit's id.</summary>
    int Id { get; }
    int X { get; }
    int Y { get; }
    int OwnerPlayerId { get; }
    int UnitTemplateId { get; }
    int HealthyTroops { get; }
    int InjuredTroops { get; }
    int InitialStrength { get; }
}
