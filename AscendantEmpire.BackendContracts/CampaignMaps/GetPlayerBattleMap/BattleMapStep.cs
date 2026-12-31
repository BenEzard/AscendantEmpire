using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record BattleMapStep : IBattleMapStep
{
    public int X { get; init; }
    public int Y { get; init; }
    public decimal? Cost { get; init; }
    public bool IsBlocked { get; init; }
    public bool IsClosedByTerrain { get; init; }
    public required IReadOnlyCollection<string> Refusals { get; init; }
    public required IReadOnlyCollection<IBattleMapEntryRefusal> EntryRefusals { get; init; }
}
