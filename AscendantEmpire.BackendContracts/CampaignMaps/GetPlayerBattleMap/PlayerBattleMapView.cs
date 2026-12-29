using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record PlayerBattleMapView : IPlayerBattleMapView
{
    public int? BattleId { get; init; }
    public int Size { get; init; }
    public required IReadOnlyCollection<IPlayerBattleMapTile> Tiles { get; init; }
    public required IReadOnlyCollection<IBattleMapObserver> Observers { get; init; }
    public required IReadOnlyCollection<IOwnBattleMapUnit> Units { get; init; }
    public required IReadOnlyCollection<IBattleMapGroupSteps> GroupSteps { get; init; }
    public required IReadOnlyCollection<IUndeployedUnit> UndeployedUnits { get; init; }
}
