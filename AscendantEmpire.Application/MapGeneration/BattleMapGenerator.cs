using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration;

/// <summary>
/// Generates the terrain of one Battle Map.
/// </summary>
/// <remarks>
/// <para>
/// A Battle Map is a window onto one landscape that covers the whole campaign map, so neighbouring maps always meet. The window takes in the campaign tile and a border of the
/// tiles around it, and the border is part of the map's size.
/// </para>
/// <para>
/// The same seed, size and campaign tiles always give the same terrain, which is what lets the Map Editor preview a game's Battle Maps.
/// </para>
/// </remarks>
internal static class BattleMapGenerator
{
    /// <summary>How many tiles along each side of a Battle Map belong to the neighbouring campaign tile.</summary>
    internal const int BORDER_WIDTH = 2;

    /// <summary>
    /// A Battle Map's tiles, row by row from the north-west corner: tile (x, y) is at <c>y * size + x</c>.
    /// </summary>
    internal sealed record BattleMapData(BattleMapAltitude[] Altitudes, BiomeType[] Biomes);

    /// <param name="seed">The landscape seed. Every Battle Map in a game must share it, or their edges will not meet.</param>
    /// <param name="battleSize">The width and height of the map, border included.</param>
    /// <param name="neighbourhood">The campaign tile to generate, and the tiles around it.</param>
    /// <exception cref="ArgumentOutOfRangeException">The size leaves no room inside the border.</exception>
    internal static BattleMapData Generate(long seed, int battleSize, CampaignNeighbourhood neighbourhood)
    {
        ArgumentNullException.ThrowIfNull(neighbourhood);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(battleSize, BORDER_WIDTH * 2);

        int inner = battleSize - (BORDER_WIDTH * 2);
        int firstCellX = (neighbourhood.Centre.X * inner) - BORDER_WIDTH;
        int firstCellY = (neighbourhood.Centre.Y * inner) - BORDER_WIDTH;

        LandscapeTerrain terrain = new(seed, inner, neighbourhood);
        BattleMapAltitude[] altitudes = new BattleMapAltitude[battleSize * battleSize];
        BiomeType[] biomes = new BiomeType[battleSize * battleSize];

        for (int y = 0; y < battleSize; y++)
        {
            for (int x = 0; x < battleSize; x++)
            {
                int index = (y * battleSize) + x;
                int altitude = terrain.GetAltitude(firstCellX + x, firstCellY + y);

                altitudes[index] = (BattleMapAltitude)altitude;
                biomes[index] = terrain.GetBiome(firstCellX + x, firstCellY + y, altitude);
            }
        }

        return new BattleMapData(altitudes, biomes);
    }
}
