using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for the streams too small for the campaign map: how often they appear, where they run, how they end, and that the maps sharing them agree.
/// </summary>
/// <remarks>
/// Each test looks at tile (2, 2) of a small map, whose cells run from <c>2 * inner</c> to <c>3 * inner - 1</c> each way.
/// </remarks>
[TestFixture(14)]
[TestFixture(47)]
internal class LandscapeStreamsTests(int inner)
{
    private const int _SEED_COUNT = 100;

    private static readonly BattleMapBiomeType[] _POOLS = [BattleMapBiomeType.WaterBody, BattleMapBiomeType.Marsh, BattleMapBiomeType.Bog];

    private static IEnumerable<long> Seeds => Enumerable.Range(1, _SEED_COUNT).Select(seed => (long)seed);

    private static NeighbourhoodBuilder Map(BiomeType biome, CampaignMapGeographyType geography)
    {
        return new NeighbourhoodBuilder(width: 5, height: 5, wraps: false).Fill(biome, geography);
    }

    /// <summary>The streams, lakes and swamps of tile (2, 2) alone.</summary>
    private Dictionary<(int X, int Y), BattleMapBiomeType> Covers(long seed, CampaignNeighbourhood neighbourhood)
    {
        return LandscapeStreams.Find(seed, inner, neighbourhood, new LandscapeTerrain(seed, inner, neighbourhood), 2 * inner, 2 * inner, inner);
    }

    private static IEnumerable<(int X, int Y)> Adjacent((int X, int Y) cell)
    {
        return [(cell.X - 1, cell.Y), (cell.X + 1, cell.Y), (cell.X, cell.Y - 1), (cell.X, cell.Y + 1)];
    }

    /// <summary>The cells of one stream after another, each found by walking from a cell to every stream cell joined to it.</summary>
    private static List<HashSet<(int X, int Y)>> Streams(Dictionary<(int X, int Y), BattleMapBiomeType> covers)
    {
        HashSet<(int X, int Y)> unvisited = [.. covers.Where(cover => cover.Value == BattleMapBiomeType.Stream).Select(cover => cover.Key)];
        List<HashSet<(int X, int Y)>> streams = [];

        while (unvisited.Count > 0)
        {
            (int X, int Y) first = unvisited.First();
            HashSet<(int X, int Y)> stream = [first];
            Queue<(int X, int Y)> queue = new([first]);

            unvisited.Remove(first);

            while (queue.TryDequeue(out (int X, int Y) cell))
            {
                foreach ((int X, int Y) next in Adjacent(cell).Where(unvisited.Remove))
                {
                    stream.Add(next);
                    queue.Enqueue(next);
                }
            }

            streams.Add(stream);
        }

        return streams;
    }

    [Test, Description("A tile has streams three times in ten, and a fifth of those have two, the most a tile may have.")]
    public void StreamCountFollowsItsChances()
    {
        double[] draws = [.. Enumerable.Range(0, 10000).Select(step => step / 10000.0)];
        int[] counts = [.. draws.Select(LandscapeStreams.GetStreamCount)];

        Assert.That(counts, Is.All.InRange(0, 2));
        Assert.That(counts.Count(count => count > 0) / (double)counts.Length, Is.EqualTo(LandscapeStreams.STREAM_CHANCE).Within(0.001));
        Assert.That(counts.Count(count => count == 2) / (double)counts.Count(count => count > 0), Is.EqualTo(LandscapeStreams.TWO_STREAMS_SHARE).Within(0.002));
    }

    [Test, Description("About three land tiles in ten carry streams once the land is generated, and no tile ever shows more than two.")]
    public void StreamsAreOccasionalAndAtMostTwo()
    {
        CampaignNeighbourhood neighbourhood = Map(BiomeType.Grassland, CampaignMapGeographyType.Hilly).Build(2, 2);
        int tilesWithStreams = 0;

        foreach (long seed in Seeds)
        {
            Dictionary<(int X, int Y), BattleMapBiomeType> covers = Covers(seed, neighbourhood);

            Assert.That(Streams(covers), Has.Count.AtMost(2), $"Seed {seed}.");
            tilesWithStreams += covers.ContainsValue(BattleMapBiomeType.Stream) ? 1 : 0;
        }

        Assert.That(tilesWithStreams / (double)_SEED_COUNT, Is.InRange(0.2, 0.4));
    }

    [Test, Description("A stream never leaves its own campaign tile, so the campaign map's tiles stay independent of each other.")]
    public void StreamsStayInsideTheirTile()
    {
        CampaignNeighbourhood neighbourhood = Map(BiomeType.Forest, CampaignMapGeographyType.Hilly).River(2, 2, RiverEdgeSide.East, RiverWidth.Medium).Build(2, 2);

        foreach (long seed in Seeds)
        {
            Assert.That(Covers(seed, neighbourhood).Keys, Is.All.Matches<(int X, int Y)>(cell => cell.X / inner == 2 && cell.Y / inner == 2), $"Seed {seed}.");
        }
    }

    [Test, Description("A stream follows the land: from one end to the other it only ever goes down or along, never down and then back up, though it may fall down a cliff.")]
    public void StreamsNeverClimb()
    {
        CampaignNeighbourhood neighbourhood = Map(BiomeType.Grassland, CampaignMapGeographyType.Hilly).River(2, 2, RiverEdgeSide.South, RiverWidth.Large).Build(2, 2);
        int streamsChecked = 0;

        foreach (long seed in Seeds)
        {
            LandscapeTerrain terrain = new(seed, inner, neighbourhood);

            foreach (HashSet<(int X, int Y)> stream in Streams(Covers(seed, neighbourhood)))
            {
                (int X, int Y)[] ends = [.. stream.Where(cell => Adjacent(cell).Count(stream.Contains) <= 1)];

                // Two streams that join make a fork, which has no single line to follow.
                if (ends.Length != 2 || stream.Any(cell => Adjacent(cell).Count(stream.Contains) > 2))
                {
                    continue;
                }

                int[] altitudes = [.. Walk(stream, ends[0]).Select(cell => terrain.GetAltitude(cell.X, cell.Y))];
                bool isDownhill = altitudes.Zip(altitudes.Skip(1)).All(pair => pair.Second <= pair.First);
                bool isUphill = altitudes.Zip(altitudes.Skip(1)).All(pair => pair.Second >= pair.First);

                Assert.That(isDownhill || isUphill, Is.True, $"Seed {seed}: {string.Join(", ", altitudes)}.");
                streamsChecked++;
            }
        }

        Assert.That(streamsChecked, Is.GreaterThan(_SEED_COUNT / 10));
    }

    private static IEnumerable<(int X, int Y)> Walk(HashSet<(int X, int Y)> stream, (int X, int Y) start)
    {
        HashSet<(int X, int Y)> walked = [start];
        (int X, int Y)? cell = start;

        while (cell is (int X, int Y) current)
        {
            yield return current;

            cell = Adjacent(current).Where(next => stream.Contains(next) && walked.Add(next)).Cast<(int X, int Y)?>().FirstOrDefault();
        }
    }

    [TestCase(BiomeType.Grassland, CampaignMapGeographyType.Hilly, true, Description = "Among hills with a river, every stream ends at the river, at another stream, or in a lake or swamp.")]
    [TestCase(BiomeType.Grassland, CampaignMapGeographyType.Flat, false, Description = "On dry flat land a stream with no river to reach ends in a lake or swamp of its own.")]
    public void StreamsEndAtWaterOrAPool(BiomeType biome, CampaignMapGeographyType geography, bool hasRiver)
    {
        NeighbourhoodBuilder map = Map(biome, geography);
        CampaignNeighbourhood neighbourhood = (hasRiver ? map.River(2, 2, RiverEdgeSide.East, RiverWidth.Large) : map).Build(2, 2);

        foreach (long seed in Seeds)
        {
            LandscapeTerrain terrain = new(seed, inner, neighbourhood);
            Dictionary<(int X, int Y), BattleMapBiomeType> covers = Covers(seed, neighbourhood);

            foreach (HashSet<(int X, int Y)> stream in Streams(covers))
            {
                bool endsAtWater = stream.SelectMany(Adjacent).Any(cell => terrain.GetAltitude(cell.X, cell.Y) < 0);
                bool endsInAPool = stream.SelectMany(Adjacent).Any(cell => covers.TryGetValue(cell, out BattleMapBiomeType cover) && _POOLS.Contains(cover));

                Assert.That(endsAtWater || endsInAPool, Is.True, $"Seed {seed}.");
            }
        }
    }

    [TestCase(BiomeType.Desert, new[] { BattleMapBiomeType.WaterBody }, Description = "Desert has no swamp, so a stream there always ends in a lake.")]
    [TestCase(BiomeType.Tundra, new[] { BattleMapBiomeType.WaterBody, BattleMapBiomeType.Bog }, Description = "A tundra stream ends in a lake or a bog, about evenly.")]
    [TestCase(BiomeType.Forest, new[] { BattleMapBiomeType.WaterBody, BattleMapBiomeType.Marsh }, Description = "A forest stream ends in a lake or a marsh, about evenly.")]
    public void PoolsSuitTheirBiome(BiomeType biome, BattleMapBiomeType[] expected)
    {
        CampaignNeighbourhood neighbourhood = Map(biome, CampaignMapGeographyType.Flat).Build(2, 2);
        HashSet<BattleMapBiomeType> seen = [];

        foreach (long seed in Seeds)
        {
            seen.UnionWith(Covers(seed, neighbourhood).Values.Where(_POOLS.Contains));
        }

        Assert.That(seen, Is.EquivalentTo(expected));
    }

    [Test, Description("Sea tiles have no streams, since a stream is land's ground cover.")]
    public void SeaHasNoStreams()
    {
        CampaignNeighbourhood neighbourhood = Map(BiomeType.Coastal, CampaignMapGeographyType.ShallowWater).Build(2, 2);

        Assert.That(Seeds.Take(40).Select(seed => Covers(seed, neighbourhood)), Is.All.Empty);
    }

    [Test, Description("A stream near the edge of its tile shows in the border of the next Battle Map too, and both maps draw it the same.")]
    public void NeighbouringMapsShareTheirStreams()
    {
        int size = inner + (BattleMapGenerator.BORDER_WIDTH * 2);
        int overlap = BattleMapGenerator.BORDER_WIDTH * 2;
        NeighbourhoodBuilder map = Map(BiomeType.Forest, CampaignMapGeographyType.Hilly).River(2, 2, RiverEdgeSide.South, RiverWidth.Medium);
        int streamsInOverlap = 0;

        foreach (long seed in Seeds.Take(60))
        {
            BattleMapBiomeType[] centre = BattleMapGenerator.Generate(seed, size, map.Build(2, 2)).BattleMapBiomes;
            BattleMapBiomeType[] east = BattleMapGenerator.Generate(seed, size, map.Build(3, 2)).BattleMapBiomes;

            BattleMapBiomeType[] centreOverlap = [.. Enumerable.Range(0, size).SelectMany(y => Enumerable.Range(size - overlap, overlap).Select(x => centre[(y * size) + x]))];
            BattleMapBiomeType[] eastOverlap = [.. Enumerable.Range(0, size).SelectMany(y => Enumerable.Range(0, overlap).Select(x => east[(y * size) + x]))];

            Assert.That(eastOverlap, Is.EqualTo(centreOverlap), $"Seed {seed}.");
            streamsInOverlap += centreOverlap.Contains(BattleMapBiomeType.Stream) ? 1 : 0;
        }

        Assert.That(streamsInOverlap, Is.GreaterThan(0));
    }
}
