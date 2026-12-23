using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

/// <summary>
/// One tile of a saved battle map, as it really is rather than as any Player knows it.
/// </summary>
internal readonly record struct BattleMapTerrainTile(int Id, int X, int Y, BiomeType BiomeTypeId, BattleMapBiomeType BattleMapBiomeTypeId, int AltitudeLevel, bool HasTree);

/// <summary>
/// A finished battle map's ground, with its trees.
/// </summary>
/// <param name="CampaignMapId">The campaign tile it belongs to.</param>
/// <param name="Tiles">Every tile in row order, so a tile's index is its position in <paramref name="Grid"/>.</param>
/// <param name="Grid">The same ground, for working out sight.</param>
internal sealed record BattleMapTerrain(int CampaignMapId, int BattleMapIndexId, IReadOnlyList<BattleMapTerrainTile> Tiles, BattleSightGrid Grid)
{
    /// <summary>
    /// What a Player is told whether the map does not exist or is not theirs to see, so the words never give away which.
    /// </summary>
    internal const string NOT_FOUND_MESSAGE = "There is no battle map to show for that tile.";
}
