using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// The rare crossable stretches of <see cref="RiverWidth.Medium"/> river, each a short run of river cells. A Large river never has one.
/// </summary>
/// <remarks>
/// <para>
/// A campaign tile owns the rivers on its east and south edges, as it stores them, and decides from the seed and its own position whether the Medium ones have fords and where.
/// A ford sits well along its edge, away from the corners, so it shows on the two Battle Maps either side of the river and no others, and both agree about it.
/// </para>
/// <para>
/// A stretch of Medium river therefore has a ford about <see cref="ONE_FORD_CHANCE"/> of the time and two about <see cref="TWO_FORDS_CHANCE"/>; a Battle Map with Medium rivers
/// on several edges can show more.
/// </para>
/// </remarks>
internal static class LandscapeFords
{
    /// <summary>Follows the layers the rest of the landscape uses.</summary>
    private const int _NOISE_LAYER = 13;

    /// <summary>How likely a campaign tile with a Medium river on its east or south edge is to have exactly one ford there.</summary>
    internal const double ONE_FORD_CHANCE = 0.10;

    /// <summary>How likely it is to have two, the most a tile can have.</summary>
    internal const double TWO_FORDS_CHANCE = 0.03;

    /// <summary>How far a ford reaches either side of the edge its river follows, which takes in the whole of a Medium river.</summary>
    internal const int ACROSS_REACH = 1;

    /// <summary>How far a ford runs either way along its river from its centre.</summary>
    internal const int ALONG_REACH = 1;

    /// <summary>How far from a corner a ford's centre must be, so none of it shows on a diagonal neighbour's Battle Map.</summary>
    private const int _CORNER_MARGIN = BattleMapGenerator.BORDER_WIDTH + ALONG_REACH + 1;

    private enum Draw
    {
        Count,
        FirstEdge,
        FirstPlace,
        SecondEdge,
        SecondPlace,
    }

    private enum Edge
    {
        East,
        South,
    }

    /// <summary>
    /// The ford cells within reach of a window of the landscape.
    /// </summary>
    /// <param name="inner">How many cells a campaign tile is across.</param>
    /// <param name="neighbourhood">The campaign tiles whose rivers to look for fords on.</param>
    /// <param name="firstCellX">The window's first column, numbered across the whole campaign map. It may lie off the map.</param>
    /// <param name="firstCellY">The window's first row.</param>
    /// <param name="size">The window's width and height.</param>
    /// <param name="isMediumRiver">Whether a cell belongs to a Medium river, so a ford never spreads onto a Large one.</param>
    internal static HashSet<(int X, int Y)> Find(
        long seed,
        int inner,
        CampaignNeighbourhood neighbourhood,
        int firstCellX,
        int firstCellY,
        int size,
        Func<int, int, bool> isMediumRiver)
    {
        ArgumentNullException.ThrowIfNull(neighbourhood);
        ArgumentNullException.ThrowIfNull(isMediumRiver);

        long layerSeed = unchecked((long)LandscapeMath.Hash(seed, _NOISE_LAYER, 0));
        HashSet<(int X, int Y)> fords = [];

        int firstTileX = LandscapeMath.FloorDivide(firstCellX - ACROSS_REACH, inner) - 1;
        int lastTileX = LandscapeMath.FloorDivide(firstCellX + size - 1 + ACROSS_REACH, inner);
        int firstTileY = LandscapeMath.FloorDivide(firstCellY - ACROSS_REACH, inner) - 1;
        int lastTileY = LandscapeMath.FloorDivide(firstCellY + size - 1 + ACROSS_REACH, inner);

        for (int tileY = firstTileY; tileY <= lastTileY; tileY++)
        {
            for (int tileX = firstTileX; tileX <= lastTileX; tileX++)
            {
                Edge[] edges = [.. GetMediumRiverEdges(neighbourhood, tileX, tileY)];

                if (edges.Length == 0)
                {
                    continue;
                }

                int realX = neighbourhood.Geometry.WrapsHorizontally ? LandscapeMath.Modulo(tileX, neighbourhood.Geometry.Width) : tileX;
                int realY = neighbourhood.Geometry.WrapsVertically ? LandscapeMath.Modulo(tileY, neighbourhood.Geometry.Height) : tileY;
                long tileSeed = unchecked((long)LandscapeMath.Hash(layerSeed, realX, realY));
                int count = GetFordCount(GetDraw(tileSeed, Draw.Count));

                if (count >= 1)
                {
                    AddFord(fords, tileX, tileY, inner, edges, GetDraw(tileSeed, Draw.FirstEdge), GetDraw(tileSeed, Draw.FirstPlace), isMediumRiver);
                }

                if (count >= 2)
                {
                    AddFord(fords, tileX, tileY, inner, edges, GetDraw(tileSeed, Draw.SecondEdge), GetDraw(tileSeed, Draw.SecondPlace), isMediumRiver);
                }
            }
        }

        return fords;
    }

    internal static int GetFordCount(double draw)
    {
        if (draw < TWO_FORDS_CHANCE)
        {
            return 2;
        }

        return draw < TWO_FORDS_CHANCE + ONE_FORD_CHANCE ? 1 : 0;
    }

    private static IEnumerable<Edge> GetMediumRiverEdges(CampaignNeighbourhood neighbourhood, int tileX, int tileY)
    {
        if (neighbourhood.GetEastRiver(tileX, tileY) == RiverWidth.Medium)
        {
            yield return Edge.East;
        }

        if (neighbourhood.GetSouthRiver(tileX, tileY) == RiverWidth.Medium)
        {
            yield return Edge.South;
        }
    }

    private static void AddFord(HashSet<(int X, int Y)> fords, int tileX, int tileY, int inner, Edge[] edges, double edgeDraw, double placeDraw, Func<int, int, bool> isMediumRiver)
    {
        Edge edge = edges[(int)(edgeDraw * edges.Length)];
        int span = Math.Max(1, inner - (_CORNER_MARGIN * 2));
        int along = Math.Min(_CORNER_MARGIN, (inner - 1) / 2) + (int)(placeDraw * span);

        // Across runs from the near side of the edge's line to the far side; along runs with the river.
        int line = edge == Edge.East ? (tileX + 1) * inner : (tileY + 1) * inner;
        int centre = edge == Edge.East ? (tileY * inner) + along : (tileX * inner) + along;

        for (int across = line - ACROSS_REACH; across < line + ACROSS_REACH; across++)
        {
            for (int step = centre - ALONG_REACH; step <= centre + ALONG_REACH; step++)
            {
                (int X, int Y) cell = edge == Edge.East ? (across, step) : (step, across);

                if (isMediumRiver(cell.X, cell.Y))
                {
                    fords.Add(cell);
                }
            }
        }
    }

    private static double GetDraw(long tileSeed, Draw draw)
    {
        return (LandscapeMath.Hash(tileSeed, (int)draw, 0) >> 11) / (double)(1UL << 53);
    }
}
