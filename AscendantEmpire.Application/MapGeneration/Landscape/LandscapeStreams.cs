using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// The streams too small for the campaign map that run across some of its tiles, and the lakes and swamps some of them end in.
/// </summary>
/// <remarks>
/// <para>
/// A stream is ground cover, not water: it keeps the height of the land it crosses, so it can follow a hillside and fall down a cliff. It begins on high ground and runs
/// downhill, never climbing again, to a river, the sea or another stream. One that can reach none of them ends at the lowest ground it can reach, in a lake or a swamp.
/// </para>
/// <para>
/// A stream never leaves its campaign tile. It is worked out from the seed, the tile's position and the height of the tile's cells and the ring around them, so every Battle
/// Map that shows the tile, as its own or in its border, draws the same streams.
/// </para>
/// </remarks>
internal static class LandscapeStreams
{
    /// <summary>Follows the layers the rest of the landscape uses.</summary>
    private const int _NOISE_LAYER = 14;

    /// <summary>How likely a land tile is to have streams.</summary>
    internal const double STREAM_CHANCE = 0.3;

    /// <summary>The share of tiles with streams that have two, the most a tile can have.</summary>
    internal const double TWO_STREAMS_SHARE = 0.2;

    /// <summary>How likely a stream ending at a low point is to end in a swamp rather than a lake, where its biome has a swamp.</summary>
    internal const double SWAMP_CHANCE = 0.5;

    /// <summary>The fewest cells a stream that reaches a river, the sea or another stream runs across.</summary>
    internal const int SHORTEST = 4;

    /// <summary>How far inside its tile's edge a stream must begin.</summary>
    private const int _SOURCE_MARGIN = 2;

    /// <summary>The share of a tile's highest ground a stream may begin on.</summary>
    private const double _SOURCE_SHARE = 0.25;

    /// <summary>How much the cost of a step varies, which makes a stream meander instead of running straight.</summary>
    private const double _MEANDER = 1.5;

    private const int _SMALLEST_LAKE = 1;
    private const int _LARGEST_LAKE = 2;

    private enum Draw
    {
        Count,
        Source,
        LakeSize,
        Swamp,
    }

    /// <summary>
    /// The ground cover of every stream, lake and swamp on the campaign tiles a window of the landscape touches, by cell.
    /// </summary>
    /// <param name="inner">How many cells a campaign tile is across.</param>
    /// <param name="neighbourhood">The campaign tiles to look for streams on.</param>
    /// <param name="terrain">The landscape the streams run over.</param>
    /// <param name="firstCellX">The window's first column, numbered across the whole campaign map. It may lie off the map.</param>
    /// <param name="firstCellY">The window's first row.</param>
    /// <param name="size">The window's width and height.</param>
    internal static Dictionary<(int X, int Y), BattleMapBiomeType> Find(
        long seed,
        int inner,
        CampaignNeighbourhood neighbourhood,
        LandscapeTerrain terrain,
        int firstCellX,
        int firstCellY,
        int size)
    {
        ArgumentNullException.ThrowIfNull(neighbourhood);
        ArgumentNullException.ThrowIfNull(terrain);

        long layerSeed = unchecked((long)LandscapeMath.Hash(seed, _NOISE_LAYER, 0));
        Dictionary<(int X, int Y), BattleMapBiomeType> covers = [];

        for (int tileY = LandscapeMath.FloorDivide(firstCellY, inner); tileY <= LandscapeMath.FloorDivide(firstCellY + size - 1, inner); tileY++)
        {
            for (int tileX = LandscapeMath.FloorDivide(firstCellX, inner); tileX <= LandscapeMath.FloorDivide(firstCellX + size - 1, inner); tileX++)
            {
                if (neighbourhood.IsOffTheMap(tileX, tileY) || neighbourhood.GetTile(tileX, tileY).IsSea)
                {
                    continue;
                }

                int realX = neighbourhood.Geometry.WrapsHorizontally ? LandscapeMath.Modulo(tileX, neighbourhood.Geometry.Width) : tileX;
                int realY = neighbourhood.Geometry.WrapsVertically ? LandscapeMath.Modulo(tileY, neighbourhood.Geometry.Height) : tileY;
                long tileSeed = unchecked((long)LandscapeMath.Hash(layerSeed, realX, realY));
                int count = GetStreamCount(GetDraw(tileSeed, Draw.Count, 0));

                if (count == 0)
                {
                    continue;
                }

                StreamTile tile = new(tileSeed, inner, tileX * inner, tileY * inner, terrain);

                for (int stream = 0; stream < count; stream++)
                {
                    if (!tile.AddStream(stream))
                    {
                        break;
                    }
                }

                tile.CopyTo(covers);
            }
        }

        return covers;
    }

    internal static int GetStreamCount(double draw)
    {
        if (draw < STREAM_CHANCE * TWO_STREAMS_SHARE)
        {
            return 2;
        }

        return draw < STREAM_CHANCE ? 1 : 0;
    }

    private static double GetDraw(long tileSeed, Draw draw, int stream)
    {
        return ToUnit(LandscapeMath.Hash(tileSeed, (int)draw, stream));
    }

    private static double ToUnit(ulong hash)
    {
        return (hash >> 11) / (double)(1UL << 53);
    }

    /// <summary>
    /// One campaign tile's cells and the ring of cells around it, on which its streams are traced.
    /// </summary>
    private sealed class StreamTile
    {
        private readonly long _tileSeed;
        private readonly int _inner;
        private readonly int _originX;
        private readonly int _originY;
        private readonly int _span;
        private readonly LandscapeTerrain _terrain;
        private readonly int[] _altitudes;
        private readonly double[] _stepCosts;
        private readonly BattleMapBiomeType?[] _covers;

        internal StreamTile(long tileSeed, int inner, int originX, int originY, LandscapeTerrain terrain)
        {
            _tileSeed = tileSeed;
            _inner = inner;
            _originX = originX;
            _originY = originY;
            _span = inner + 2;
            _terrain = terrain;
            _altitudes = new int[_span * _span];
            _stepCosts = new double[_span * _span];
            _covers = new BattleMapBiomeType?[_span * _span];

            long meanderSeed = unchecked((long)LandscapeMath.Hash(tileSeed, -1, -1));

            for (int row = -1; row <= inner; row++)
            {
                for (int column = -1; column <= inner; column++)
                {
                    int index = ToIndex(column, row);

                    _altitudes[index] = terrain.GetAltitude(originX + column, originY + row);

                    // Cells are numbered within the tile, so a wrapped tile meanders the same whichever side of the map it is reached from.
                    _stepCosts[index] = 1 + (_MEANDER * ToUnit(LandscapeMath.Hash(meanderSeed, column, row)));
                }
            }
        }

        /// <summary>
        /// Traces one more stream, or returns <see langword="false"/> when the tile has nowhere left for one to begin.
        /// </summary>
        internal bool AddStream(int stream)
        {
            (double[] costs, int[] steps, int[] downstream) = SearchUpFromSinks();
            int? source = ChooseSource(stream, costs, steps);

            if (source is not int start)
            {
                return false;
            }

            if (!double.IsPositiveInfinity(costs[start]))
            {
                for (int index = start; !IsSink(index); index = downstream[index])
                {
                    _covers[index] = BattleMapBiomeType.Stream;
                }

                return true;
            }

            EndAtLowPoint(stream, start);

            return true;
        }

        internal void CopyTo(Dictionary<(int X, int Y), BattleMapBiomeType> covers)
        {
            for (int row = 0; row < _inner; row++)
            {
                for (int column = 0; column < _inner; column++)
                {
                    if (_covers[ToIndex(column, row)] is BattleMapBiomeType cover)
                    {
                        covers[(_originX + column, _originY + row)] = cover;
                    }
                }
            }
        }

        /// <summary>
        /// How cheaply each cell of the tile can be reached by climbing from water or an earlier stream, never going down, and the next cell on the way back.
        /// </summary>
        private (double[] Costs, int[] Steps, int[] Downstream) SearchUpFromSinks()
        {
            double[] costs = new double[_span * _span];
            int[] steps = new int[_span * _span];
            int[] downstream = new int[_span * _span];
            PriorityQueue<int, double> queue = new();

            Array.Fill(costs, double.PositiveInfinity);

            for (int index = 0; index < costs.Length; index++)
            {
                if (IsSink(index))
                {
                    costs[index] = 0;
                    queue.Enqueue(index, 0);
                }
            }

            while (queue.TryDequeue(out int index, out double cost))
            {
                if (cost > costs[index])
                {
                    continue;
                }

                foreach (int next in GetNeighbours(index))
                {
                    if (!IsInside(next) || IsSink(next) || _altitudes[next] < _altitudes[index])
                    {
                        continue;
                    }

                    double nextCost = cost + _stepCosts[next];

                    if (nextCost < costs[next])
                    {
                        costs[next] = nextCost;
                        steps[next] = steps[index] + 1;
                        downstream[next] = index;
                        queue.Enqueue(next, nextCost);
                    }
                }
            }

            return (costs, steps, downstream);
        }

        /// <summary>
        /// A cell on the tile's high ground, well inside its edge, that is far enough from water and earlier streams to make a stream of its own.
        /// </summary>
        private int? ChooseSource(int stream, double[] costs, int[] steps)
        {
            List<int> candidates = [];

            for (int row = _SOURCE_MARGIN; row < _inner - _SOURCE_MARGIN; row++)
            {
                for (int column = _SOURCE_MARGIN; column < _inner - _SOURCE_MARGIN; column++)
                {
                    int index = ToIndex(column, row);

                    if (!IsSink(index) && (double.IsPositiveInfinity(costs[index]) || steps[index] >= SHORTEST))
                    {
                        candidates.Add(index);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            int[] highest = [.. candidates.OrderByDescending(index => _altitudes[index]).ThenBy(index => _stepCosts[index]).ThenBy(index => index)];
            int choices = Math.Max(1, (int)Math.Ceiling(highest.Length * _SOURCE_SHARE));

            return highest[(int)(GetDraw(_tileSeed, Draw.Source, stream) * choices)];
        }

        /// <summary>
        /// Runs a stream that can reach no water downhill to the lowest ground it can reach, and puts a lake or a swamp there.
        /// </summary>
        private void EndAtLowPoint(int stream, int start)
        {
            double[] costs = new double[_span * _span];
            int[] upstream = new int[_span * _span];
            PriorityQueue<int, double> queue = new();

            Array.Fill(costs, double.PositiveInfinity);
            costs[start] = 0;
            queue.Enqueue(start, 0);

            while (queue.TryDequeue(out int index, out double cost))
            {
                if (cost > costs[index])
                {
                    continue;
                }

                foreach (int next in GetNeighbours(index))
                {
                    if (!IsInside(next) || IsSink(next) || _altitudes[next] > _altitudes[index])
                    {
                        continue;
                    }

                    double nextCost = cost + _stepCosts[next];

                    if (nextCost < costs[next])
                    {
                        costs[next] = nextCost;
                        upstream[next] = index;
                        queue.Enqueue(next, nextCost);
                    }
                }
            }

            // The lowest ground reached, and of that the furthest, so the stream runs as far as the land lets it.
            int end = Enumerable.Range(0, costs.Length)
                .Where(index => !double.IsPositiveInfinity(costs[index]))
                .OrderBy(index => _altitudes[index])
                .ThenByDescending(index => costs[index])
                .ThenBy(index => index)
                .First();

            for (int index = end; index != start; index = upstream[index])
            {
                _covers[index] = BattleMapBiomeType.Stream;
            }

            _covers[start] = BattleMapBiomeType.Stream;

            AddPool(stream, end);
        }

        /// <summary>
        /// Floods the level ground round a stream's end with a lake or, where the biome has one, sometimes a swamp.
        /// </summary>
        private void AddPool(int stream, int end)
        {
            int endColumn = (end % _span) - 1;
            int endRow = (end / _span) - 1;
            int altitude = _altitudes[end];
            int radius = _SMALLEST_LAKE + (int)(GetDraw(_tileSeed, Draw.LakeSize, stream) * (_LARGEST_LAKE - _SMALLEST_LAKE + 1));
            BattleMapBiomeType pool = ChoosePool(stream, _terrain.GetBiome(_originX + endColumn, _originY + endRow, altitude));

            _covers[end] = pool;

            for (int row = endRow - radius; row <= endRow + radius; row++)
            {
                for (int column = endColumn - radius; column <= endColumn + radius; column++)
                {
                    int across = column - endColumn;
                    int down = row - endRow;

                    if (column < 0 || column >= _inner || row < 0 || row >= _inner || (across * across) + (down * down) > radius * radius)
                    {
                        continue;
                    }

                    int index = ToIndex(column, row);

                    if (!IsSink(index) && _altitudes[index] == altitude)
                    {
                        _covers[index] = pool;
                    }
                }
            }
        }

        private BattleMapBiomeType ChoosePool(int stream, BiomeType biome)
        {
            BattleMapBiomeType? swamp = biome switch
            {
                BiomeType.Grassland or BiomeType.Woodland or BiomeType.Forest or BiomeType.Jungle => BattleMapBiomeType.Marsh,
                BiomeType.Tundra => BattleMapBiomeType.Bog,
                _ => null,
            };

            return swamp is BattleMapBiomeType chosen && GetDraw(_tileSeed, Draw.Swamp, stream) < SWAMP_CHANCE ? chosen : BattleMapBiomeType.WaterBody;
        }

        /// <summary>Water, or a stream, lake or swamp already traced, any of which a stream may end against.</summary>
        private bool IsSink(int index)
        {
            return _altitudes[index] < 0 || _covers[index] is not null;
        }

        private bool IsInside(int index)
        {
            int column = (index % _span) - 1;
            int row = (index / _span) - 1;

            return column >= 0 && column < _inner && row >= 0 && row < _inner;
        }

        /// <summary>The cells beside one, within the tile and its ring. The ring only ever holds water for a stream to end at.</summary>
        private IEnumerable<int> GetNeighbours(int index)
        {
            int column = index % _span;
            int row = index / _span;

            if (column > 0)
            {
                yield return index - 1;
            }

            if (column < _span - 1)
            {
                yield return index + 1;
            }

            if (row > 0)
            {
                yield return index - _span;
            }

            if (row < _span - 1)
            {
                yield return index + _span;
            }
        }

        private int ToIndex(int column, int row)
        {
            return ((row + 1) * _span) + column + 1;
        }
    }
}
