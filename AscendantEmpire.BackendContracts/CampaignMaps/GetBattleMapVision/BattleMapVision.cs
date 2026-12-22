using AscendantEmpire.FrontendContracts.CampaignMaps.GetBattleMapVision;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetBattleMapVision;

public record BattleMapVision : IBattleMapVision
{
    public int Size { get; init; }
    public int Range { get; init; }
    public required IReadOnlyCollection<IBattleMapVisionTile> Tiles { get; init; }
}
