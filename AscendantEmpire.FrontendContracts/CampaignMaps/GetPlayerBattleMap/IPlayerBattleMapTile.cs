using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// One battle tile. Everything but its position is null until the Player has explored it.
/// </summary>
public interface IPlayerBattleMapTile
{
    int X { get; }
    int Y { get; }
    BiomeType? BiomeTypeId { get; }

    /// <summary>The detailed ground cover: a sub-biome, a ford, or the plain row of <see cref="BiomeTypeId"/>.</summary>
    BattleMapBiomeType? BattleMapBiomeTypeId { get; }

    /// <summary>How high the tile stands: negative is water, zero and up is land.</summary>
    int? AltitudeLevel { get; }

    bool? HasTree { get; }
}
