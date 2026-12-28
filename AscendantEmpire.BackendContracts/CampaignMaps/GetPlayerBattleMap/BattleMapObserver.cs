using AscendantEmpire.Domain.Enums;
using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record BattleMapObserver : IBattleMapObserver
{
    public RecordType RecordType { get; init; }
    public int Id { get; init; }
    public int? BattleGroupNumber { get; init; }
    public required IReadOnlyCollection<FrontendContracts.Maps.ICoord> WatchedTiles { get; init; }
    public required IReadOnlyCollection<IBattleMapUnit> Enemies { get; init; }
}
