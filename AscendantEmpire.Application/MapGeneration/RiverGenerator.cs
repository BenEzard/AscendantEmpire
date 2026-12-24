using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration;

/// <summary>
/// Lays a network of rivers along the edges between the tiles of a generated campaign map.
/// </summary>
/// <remarks>
/// <para>
/// Rivers run along edges, so the network is worked out on the tile corners. Each corner takes the mean height of the four tiles that meet at it, and
/// the corners touching water are the sea. Flooding outwards from the sea, lowest first, gives every corner one way down towards it; a river is the
/// line of corners from a source down that way, which ends at the coast or where it meets an earlier river.
/// </para>
/// <para>
/// Sources rise on hills and mountains, never in the biomes <see cref="RiverSettings.NoSourceBiomes"/> names, about one for every
/// <see cref="RiverSettings.LandTilesPerRiver"/> land tiles, and highest ground first. An edge is Large once <see cref="RiverSettings.LargeCatchment"/>
/// river edges drain through it, so a river widens only as it runs down to the sea.
/// </para>
/// <para>
/// Rivers keep to corners with four tiles round them, so none runs along the outside of the map and none meets the far side of a wrapping one. The
/// network therefore satisfies the editor's river rules whether or not the map wraps.
/// </para>
/// </remarks>
public sealed class RiverGenerator(RiverSettings settings)
{
    /// <summary>
    /// Each tile's South and East river, indexed like the tiles: <c>y * width + x</c>.
    /// </summary>
    public sealed record RiverEdges(RiverWidth[] South, RiverWidth[] East);

    private readonly record struct Corner(int X, int Y);

    /// <param name="heightmap">Each tile's height, from 0 to 1.</param>
    /// <param name="geography">Each tile's geography, after biome assignment has made its last changes.</param>
    public RiverEdges Generate(long seed, double[] heightmap, CampaignMapGeographyType[] geography, BiomeType[] biomes, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(heightmap);
        ArgumentNullException.ThrowIfNull(geography);
        ArgumentNullException.ThrowIfNull(biomes);

        RiverWidth[] south = new RiverWidth[width * height];
        RiverWidth[] east = new RiverWidth[width * height];

        if (width < 3 || height < 3)
        {
            return new RiverEdges(south, east);
        }

        Network network = new(seed, settings, heightmap, geography, biomes, width, height);

        foreach ((int downhill, int uphill, RiverWidth riverWidth) in network.Trace())
        {
            Corner from = network.ToCorner(uphill);
            Corner to = network.ToCorner(downhill);

            if (from.Y == to.Y)
            {
                south[((from.Y - 1) * width) + Math.Min(from.X, to.X)] = riverWidth;
            }
            else
            {
                east[(Math.Min(from.Y, to.Y) * width) + from.X - 1] = riverWidth;
            }
        }

        return new RiverEdges(south, east);
    }

    /// <summary>
    /// The tile corners of one map, and the way down to the sea from each.
    /// </summary>
    private sealed class Network
    {
        private readonly RiverSettings _settings;
        private readonly int _width;
        private readonly int _height;
        private readonly int _span;
        private readonly long _sourceSeed;
        private readonly double[] _heights;
        private readonly bool[] _isCoast;
        private readonly bool[] _isLand;
        private readonly bool[] _canRise;
        private readonly int[] _downhill;
        private readonly int _landTiles;

        internal Network(long seed, RiverSettings settings, double[] heightmap, CampaignMapGeographyType[] geography, BiomeType[] biomes, int width, int height)
        {
            _settings = settings;
            _width = width;
            _height = height;
            _span = width + 1;
            _sourceSeed = unchecked((long)LandscapeMath.Hash(seed, 2, 0));
            _heights = new double[_span * (height + 1)];
            _isCoast = new bool[_heights.Length];
            _isLand = new bool[_heights.Length];
            _canRise = new bool[_heights.Length];
            _downhill = new int[_heights.Length];
            _landTiles = biomes.Count(biome => !IsWater(biome));

            long meanderSeed = unchecked((long)LandscapeMath.Hash(seed, 1, 0));

            for (int cornerY = 1; cornerY < height; cornerY++)
            {
                for (int cornerX = 1; cornerX < width; cornerX++)
                {
                    int corner = ToIndex(cornerX, cornerY);
                    int[] tiles = [((cornerY - 1) * width) + cornerX - 1, ((cornerY - 1) * width) + cornerX, (cornerY * width) + cornerX - 1, (cornerY * width) + cornerX];
                    double meander = settings.Meander * ((ToUnit(LandscapeMath.Hash(meanderSeed, cornerX, cornerY)) * 2) - 1);

                    _heights[corner] = tiles.Average(tile => heightmap[tile]) + meander;
                    _isCoast[corner] = tiles.Any(tile => IsWater(biomes[tile]));
                    _isLand[corner] = !_isCoast[corner];
                    _canRise[corner] = _isLand[corner]
                        && tiles.Any(tile => geography[tile] is CampaignMapGeographyType.Hilly or CampaignMapGeographyType.Mountainous)
                        && !tiles.Any(tile => settings.NoSourceBiomes.Contains(biomes[tile]));
                }
            }

            FloodFromTheSea();
        }

        internal Corner ToCorner(int index)
        {
            return new Corner(index % _span, index / _span);
        }

        /// <summary>
        /// Every river edge, as the corner it runs down to, the corner it runs down from, and its width.
        /// </summary>
        internal IEnumerable<(int Downhill, int Uphill, RiverWidth Width)> Trace()
        {
            bool[] isRiver = new bool[_heights.Length];
            int target = (int)Math.Round(_landTiles / (double)_settings.LandTilesPerRiver);
            int placed = 0;

            foreach (int source in ChooseSourceOrder())
            {
                if (placed >= target)
                {
                    break;
                }

                if (IsNearRiver(isRiver, source))
                {
                    continue;
                }

                List<int> course = [source];

                while (_downhill[course[^1]] >= 0 && !isRiver[course[^1]])
                {
                    course.Add(_downhill[course[^1]]);
                }

                if (course.Count - 1 < _settings.ShortestRiver)
                {
                    continue;
                }

                foreach (int corner in course)
                {
                    isRiver[corner] = true;
                }

                placed++;
            }

            return MeasureWidths(isRiver);
        }

        /// <summary>
        /// Floods outwards from the sea, lowest corner first, so every land corner it reaches learns the corner it drains to.
        /// </summary>
        /// <remarks>
        /// A corner is reached at no lower than the corner it was reached from, so a hollow is filled to its lip and drains over it rather than being cut
        /// off from the sea.
        /// </remarks>
        private void FloodFromTheSea()
        {
            PriorityQueue<int, double> queue = new();
            bool[] isReached = new bool[_heights.Length];

            Array.Fill(_downhill, -1);

            for (int corner = 0; corner < _heights.Length; corner++)
            {
                if (_isCoast[corner])
                {
                    isReached[corner] = true;
                    queue.Enqueue(corner, _heights[corner]);
                }
            }

            while (queue.TryDequeue(out int corner, out double level))
            {
                foreach (int next in GetNeighbours(corner))
                {
                    if (!_isLand[next] || isReached[next])
                    {
                        continue;
                    }

                    isReached[next] = true;
                    _downhill[next] = corner;
                    queue.Enqueue(next, Math.Max(level, _heights[next]));
                }
            }
        }

        /// <summary>
        /// The corners a river may rise at, highest first, with a little chance mixed in so the very highest ground does not take every source.
        /// </summary>
        private int[] ChooseSourceOrder()
        {
            return [.. Enumerable.Range(0, _heights.Length)
                .Where(corner => _canRise[corner] && _downhill[corner] >= 0)
                .OrderByDescending(corner => _heights[corner] + (0.25 * ToUnit(LandscapeMath.Hash(_sourceSeed, corner, 0))))
                .ThenBy(corner => corner)];
        }

        private bool IsNearRiver(bool[] isRiver, int source)
        {
            Corner centre = ToCorner(source);

            for (int cornerY = Math.Max(0, centre.Y - _settings.SourceSpacing); cornerY <= Math.Min(_height, centre.Y + _settings.SourceSpacing); cornerY++)
            {
                for (int cornerX = Math.Max(0, centre.X - _settings.SourceSpacing); cornerX <= Math.Min(_width, centre.X + _settings.SourceSpacing); cornerX++)
                {
                    if (isRiver[ToIndex(cornerX, cornerY)])
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Counts the river edges draining through each edge, from the sources down, and makes those with enough Large.
        /// </summary>
        private List<(int Downhill, int Uphill, RiverWidth Width)> MeasureWidths(bool[] isRiver)
        {
            int[] feeders = new int[_heights.Length];
            int[] catchment = new int[_heights.Length];
            Queue<int> ready = new();
            List<(int Downhill, int Uphill, RiverWidth Width)> edges = [];

            for (int corner = 0; corner < _heights.Length; corner++)
            {
                if (isRiver[corner] && _downhill[corner] >= 0)
                {
                    feeders[_downhill[corner]]++;
                }
            }

            for (int corner = 0; corner < _heights.Length; corner++)
            {
                if (isRiver[corner] && _downhill[corner] >= 0 && feeders[corner] == 0)
                {
                    ready.Enqueue(corner);
                }
            }

            while (ready.TryDequeue(out int corner))
            {
                int below = _downhill[corner];

                catchment[corner]++;
                edges.Add((below, corner, catchment[corner] >= _settings.LargeCatchment ? RiverWidth.Large : RiverWidth.Medium));

                if (_downhill[below] < 0)
                {
                    continue;
                }

                catchment[below] += catchment[corner];

                if (--feeders[below] == 0)
                {
                    ready.Enqueue(below);
                }
            }

            return edges;
        }

        private IEnumerable<int> GetNeighbours(int corner)
        {
            Corner here = ToCorner(corner);

            // Only corners with four tiles round them carry rivers, which keeps every river off the outside of the map.
            if (here.X > 1)
            {
                yield return corner - 1;
            }

            if (here.X < _width - 1)
            {
                yield return corner + 1;
            }

            if (here.Y > 1)
            {
                yield return corner - _span;
            }

            if (here.Y < _height - 1)
            {
                yield return corner + _span;
            }
        }

        private int ToIndex(int cornerX, int cornerY)
        {
            return (cornerY * _span) + cornerX;
        }

        private static bool IsWater(BiomeType biome)
        {
            return biome is BiomeType.Coastal or BiomeType.Ocean;
        }

        private static double ToUnit(ulong hash)
        {
            return (hash >> 11) / (double)(1UL << 53);
        }
    }
}
