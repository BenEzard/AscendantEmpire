using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.CampaignMaps.GetBattleMapVision;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetBattleMapVision;

public record BattleMapVisionTile : IBattleMapVisionTile
{
    public int X { get; init; }
    public int Y { get; init; }
    public BiomeType BiomeTypeId { get; init; }
    public BattleMapBiomeType BattleMapBiomeTypeId { get; init; }
    public int AltitudeLevel { get; init; }
    public bool HasTree { get; init; }
    public bool IsWatched { get; init; }
}
