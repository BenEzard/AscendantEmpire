using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record PlayerBattleMapTiles : IPlayerBattleMapTiles
{
    public required IReadOnlyCollection<FrontendContracts.Maps.ICoord> Tiles { get; init; }
}
