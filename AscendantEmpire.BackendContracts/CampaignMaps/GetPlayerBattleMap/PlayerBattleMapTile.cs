using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record PlayerBattleMapTile : IPlayerBattleMapTile
{
    public int X { get; init; }
    public int Y { get; init; }
    public BiomeType? BiomeTypeId { get; init; }
    public BattleMapBiomeType? BattleMapBiomeTypeId { get; init; }
    public int? AltitudeLevel { get; init; }
    public bool? HasTree { get; init; }
}
