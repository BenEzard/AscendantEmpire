using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// The small clusters of trees that stand on open ground, as battlefield scenery that the campaign map knows nothing about.
/// </summary>
/// <remarks>
/// <para>
/// The landscape is cut into squares, and each square may hold one cluster. A cluster's cells are ranked outwards from its centre, and a cell's tree stands when its rank is
/// within the cluster's size for the cell's own biome. A cell therefore needs only the seed, its position and its own biome, so Battle Maps that share ground agree about its
/// trees. A cluster that crosses into another biome takes that biome's size there, so it thins out or stops at the border.
/// </para>
/// <para>
/// Clusters hold no timber, so they never thin or regrow. See "Trees" in <c>docs/campaign-and-battle-maps.md</c>.
/// </para>
/// </remarks>
internal static class LandscapeTreeClusters
{
    /// <summary>Follows the layers the rest of the landscape uses.</summary>
    private const int _NOISE_LAYER = 11;

    /// <summary>How many cells across each square that may hold a cluster is.</summary>
    internal const int SPACING = 12;

    /// <summary>How far a cluster's trees can stand from its centre. Within this reach there are 13 cells, so room for the largest cluster.</summary>
    internal const int REACH = 2;

    private const int _SQUARE_SEARCH = 2;

    private const int _JITTER_DRAW_BASE = 16;

    // Under the gap of 2 to the outer ring, so the inner cells all come first and a cluster stays in one piece.
    private const double _JITTER = 1.5;

    private static readonly (int X, int Y)[] _OFFSETS = [.. GetOffsets()];

    private static readonly Dictionary<BiomeType, ClusterRule> _RULES = new()
    {
        [BiomeType.Grassland] = new ClusterRule(Chance: 0.35, Smallest: 4, Largest: 10),
        [BiomeType.Arid] = new ClusterRule(Chance: 0.15, Smallest: 1, Largest: 3),
        [BiomeType.Tundra] = new ClusterRule(Chance: 0.15, Smallest: 1, Largest: 3, StandChance: 0.2, StandLargest: 6),
    };

    private enum Draw
    {
        CentreX,
        CentreY,
        Presence,
        Size,
        Stand,
    }

    /// <summary>
    /// How likely a square is to hold a cluster, and how many trees it has.
    /// </summary>
    /// <param name="StandChance">How likely a cluster is to be a larger stand, of between <paramref name="Largest"/> + 1 and <paramref name="StandLargest"/> trees.</param>
    private sealed record ClusterRule(double Chance, int Smallest, int Largest, double StandChance = 0, int StandLargest = 0);

    internal static bool CanHoldCluster(BiomeType biome)
    {
        return _RULES.ContainsKey(biome);
    }

    /// <summary>
    /// Whether a cluster's tree stands on this cell.
    /// </summary>
    /// <param name="cellX">The cell's column, numbered across the whole campaign map. It may lie off the map.</param>
    /// <param name="cellY">The cell's row.</param>
    /// <param name="inner">How many cells a campaign tile is across.</param>
    /// <param name="biome">The cell's own biome.</param>
    internal static bool HasTree(long seed, int cellX, int cellY, int inner, CampaignMapGeometry geometry, BiomeType biome)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        if (!_RULES.TryGetValue(biome, out ClusterRule? rule))
        {
            return false;
        }

        long layerSeed = unchecked((long)LandscapeMath.Hash(seed, _NOISE_LAYER, 0));
        Axis axisX = new(cellX, geometry.WrapsHorizontally ? geometry.Width * inner : null);
        Axis axisY = new(cellY, geometry.WrapsVertically ? geometry.Height * inner : null);

        foreach (int squareY in axisY.GetSquaresNearby())
        {
            foreach (int squareX in axisX.GetSquaresNearby())
            {
                long squareSeed = unchecked((long)LandscapeMath.Hash(layerSeed, squareX, squareY));

                if (GetDraw(squareSeed, (int)Draw.Presence) >= rule.Chance)
                {
                    continue;
                }

                int? offsetX = axisX.GetOffsetFromCentre(squareX, GetDraw(squareSeed, (int)Draw.CentreX));
                int? offsetY = axisY.GetOffsetFromCentre(squareY, GetDraw(squareSeed, (int)Draw.CentreY));

                if (offsetX is null || offsetY is null)
                {
                    continue;
                }

                int position = Array.IndexOf(_OFFSETS, (offsetX.Value, offsetY.Value));

                if (position >= 0 && GetRank(squareSeed, position) < GetSize(rule, squareSeed))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int GetSize(ClusterRule rule, long squareSeed)
    {
        double sizeDraw = GetDraw(squareSeed, (int)Draw.Size);

        if (GetDraw(squareSeed, (int)Draw.Stand) < rule.StandChance)
        {
            return rule.Largest + 1 + (int)(sizeDraw * (rule.StandLargest - rule.Largest));
        }

        return rule.Smallest + (int)(sizeDraw * (rule.Largest - rule.Smallest + 1));
    }

    /// <summary>
    /// Where a cell comes in its cluster: 0 for the centre, then outwards with a little jitter so that clusters are not all the same shape.
    /// </summary>
    private static int GetRank(long squareSeed, int position)
    {
        double key = GetOrderKey(squareSeed, position);

        return Enumerable.Range(0, _OFFSETS.Length).Count(other => GetOrderKey(squareSeed, other) < key);
    }

    private static double GetOrderKey(long squareSeed, int position)
    {
        (int x, int y) = _OFFSETS[position];
        int squaredDistance = (x * x) + (y * y);

        return squaredDistance == 0 ? -1 : squaredDistance + (GetDraw(squareSeed, _JITTER_DRAW_BASE + position) * _JITTER);
    }

    private static double GetDraw(long squareSeed, int draw)
    {
        return (LandscapeMath.Hash(squareSeed, draw, 0) >> 11) / (double)(1UL << 53);
    }

    private static IEnumerable<(int X, int Y)> GetOffsets()
    {
        for (int y = -REACH; y <= REACH; y++)
        {
            for (int x = -REACH; x <= REACH; x++)
            {
                if ((x * x) + (y * y) <= REACH * REACH)
                {
                    yield return (x, y);
                }
            }
        }
    }

    /// <summary>
    /// One direction across the landscape, wrapping after <paramref name="Period"/> cells when it has one.
    /// </summary>
    /// <remarks>
    /// On a wrapping axis the squares are counted from the start of the map, and the last may be short.
    /// </remarks>
    private readonly record struct Axis(int Cell, int? Period)
    {
        private int Position => Period is { } period ? LandscapeMath.Modulo(Cell, period) : Cell;

        private int SquareCount => Period is { } period ? (period + SPACING - 1) / SPACING : 0;

        /// <summary>
        /// The squares whose cluster could reach this cell. A short square at a wrap is why it searches two squares each way.
        /// </summary>
        public IEnumerable<int> GetSquaresNearby()
        {
            int square = LandscapeMath.FloorDivide(Position, SPACING);
            IEnumerable<int> squares = Enumerable.Range(square - _SQUARE_SEARCH, (_SQUARE_SEARCH * 2) + 1);
            int squareCount = SquareCount;

            return Period is null ? squares : squares.Select(nearby => LandscapeMath.Modulo(nearby, squareCount)).Distinct();
        }

        /// <summary>
        /// How far this cell lies from the square's cluster centre, or null when it is beyond the cluster's reach.
        /// </summary>
        public int? GetOffsetFromCentre(int square, double centreDraw)
        {
            int first = square * SPACING;
            int width = Period is { } period ? Math.Min(SPACING, period - first) : SPACING;
            int centre = first + (int)(centreDraw * width);
            int offset = Position - centre;

            if (Period is { } wrap)
            {
                offset = LandscapeMath.Modulo(offset + REACH, wrap) - REACH;
            }

            return Math.Abs(offset) <= REACH ? offset : null;
        }
    }
}
