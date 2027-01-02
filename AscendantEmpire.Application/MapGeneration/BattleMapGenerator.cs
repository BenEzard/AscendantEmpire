using System.Diagnostics;

using AscendantEmpire.Application.Common;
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
    /// <param name="Biomes">Each tile's campaign biome, which trees are worked out from.</param>
    /// <param name="BattleMapBiomes">Each tile's detailed ground cover.</param>
    internal sealed record BattleMapData(BattleMapAltitude[] Altitudes, BiomeType[] Biomes, BattleMapBiomeType[] BattleMapBiomes);

    /// <param name="seed">The landscape seed. Every Battle Map in a game must share it, or their edges will not meet.</param>
    /// <param name="battleSize">The width and height of the map, border included.</param>
    /// <param name="neighbourhood">The campaign tile to generate, and the tiles around it.</param>
    /// <exception cref="ArgumentOutOfRangeException">The size leaves no room inside the border.</exception>
    internal static BattleMapData Generate(long seed, int battleSize, CampaignNeighbourhood neighbourhood)
    {
        ArgumentNullException.ThrowIfNull(neighbourhood);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(battleSize, BORDER_WIDTH * 2);

        using Activity? activity = ApplicationTelemetry.Source.StartActivity("Generate battle map");

        int inner = battleSize - (BORDER_WIDTH * 2);
        int firstCellX = (neighbourhood.Centre.X * inner) - BORDER_WIDTH;
        int firstCellY = (neighbourhood.Centre.Y * inner) - BORDER_WIDTH;

        LandscapeTerrain terrain = new(seed, inner, neighbourhood);
        BattleMapAltitude[] altitudes = new BattleMapAltitude[battleSize * battleSize];
        BiomeType[] biomes = new BiomeType[battleSize * battleSize];
        BattleMapBiomeType[] battleMapBiomes = new BattleMapBiomeType[battleSize * battleSize];

        // The water around a cell decides some sub-biomes, so the window reaches past the map by as far as a cell looks.
        int margin = Math.Max(LandscapeSubBiomes.SHORE_REACH, LandscapeSubBiomes.BANK_REACH);
        int windowSize = battleSize + (margin * 2);
        int[] windowAltitudes = new int[windowSize * windowSize];
        RiverWidth[] windowRivers = new RiverWidth[windowSize * windowSize];

        for (int y = 0; y < windowSize; y++)
        {
            for (int x = 0; x < windowSize; x++)
            {
                int cellX = firstCellX - margin + x;
                int cellY = firstCellY - margin + y;

                windowAltitudes[(y * windowSize) + x] = terrain.GetAltitude(cellX, cellY);
                windowRivers[(y * windowSize) + x] = terrain.GetRiverWidth(cellX, cellY);
            }
        }

        HashSet<(int X, int Y)> fords = LandscapeFords.Find(
            seed,
            inner,
            neighbourhood,
            firstCellX,
            firstCellY,
            battleSize,
            isMediumRiver: (cellX, cellY) => terrain.GetRiverWidth(cellX, cellY) == RiverWidth.Medium);
        Dictionary<(int X, int Y), BattleMapBiomeType> streams = LandscapeStreams.Find(seed, inner, neighbourhood, terrain, firstCellX, firstCellY, battleSize);

        for (int y = 0; y < battleSize; y++)
        {
            for (int x = 0; x < battleSize; x++)
            {
                int index = (y * battleSize) + x;
                int cellX = firstCellX + x;
                int cellY = firstCellY + y;
                int windowIndex = ((y + margin) * windowSize) + x + margin;
                int altitude = windowAltitudes[windowIndex];

                if (fords.Contains((cellX, cellY)))
                {
                    // A Medium river is shallow except where it runs along a deep sea.
                    altitude = Math.Max(altitude, (int)BattleMapAltitude.ShallowWater);
                    battleMapBiomes[index] = BattleMapBiomeType.Ford;
                }

                altitudes[index] = (BattleMapAltitude)altitude;
                biomes[index] = terrain.GetBiome(cellX, cellY, altitude);

                if (streams.TryGetValue((cellX, cellY), out BattleMapBiomeType stream))
                {
                    battleMapBiomes[index] = stream;
                }
                else if (battleMapBiomes[index] != BattleMapBiomeType.Ford && windowRivers[windowIndex] != RiverWidth.None)
                {
                    battleMapBiomes[index] = windowRivers[windowIndex] == RiverWidth.Large ? BattleMapBiomeType.MajorRiver : BattleMapBiomeType.MediumRiver;
                }
                else if (battleMapBiomes[index] != BattleMapBiomeType.Ford)
                {
                    LandscapeSubBiomes.SubBiomeSite site = new(
                        biomes[index],
                        altitude,
                        NearSea: IsNear(windowAltitudes, windowRivers, windowSize, x + margin, y + margin, LandscapeSubBiomes.SHORE_REACH, isSea: true),
                        NearRiver: IsNear(windowAltitudes, windowRivers, windowSize, x + margin, y + margin, LandscapeSubBiomes.BANK_REACH, isSea: false));

                    battleMapBiomes[index] = LandscapeSubBiomes.Choose(seed, cellX, cellY, inner, neighbourhood.Geometry, site);
                }
            }
        }

        return new BattleMapData(altitudes, biomes, battleMapBiomes);
    }

    /// <summary>
    /// Whether sea, or a river, lies within <paramref name="reach"/> cells of a window cell.
    /// </summary>
    private static bool IsNear(int[] altitudes, RiverWidth[] rivers, int windowSize, int windowX, int windowY, int reach, bool isSea)
    {
        for (int y = windowY - reach; y <= windowY + reach; y++)
        {
            for (int x = windowX - reach; x <= windowX + reach; x++)
            {
                int index = (y * windowSize) + x;
                bool isRiver = rivers[index] != RiverWidth.None;
                bool matches = isSea ? altitudes[index] < 0 && !isRiver : isRiver;

                if (matches)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
