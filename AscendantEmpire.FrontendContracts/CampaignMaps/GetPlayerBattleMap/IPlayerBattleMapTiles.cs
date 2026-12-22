using AscendantEmpire.FrontendContracts.Maps;

namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// The campaign tiles whose battle map the Player can open.
/// </summary>
public interface IPlayerBattleMapTiles
{
    IReadOnlyCollection<ICoord> Tiles { get; }
}
