using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.MapGallery.Classes;
using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Application.MapGeneration.Noise;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for the rivers laid on a generated campaign map: that the editor would accept them, how many there are, and where they rise.
/// </summary>
/// <remarks>
/// Most tests run the same pipeline the Perlin noise generator does, so they see the coasts, hills and biomes real maps have.
/// </remarks>
[TestFixture]
internal class RiverGeneratorTests
{
    private const int _WIDTH = 60;
    private const int _HEIGHT = 40;

    private static readonly RiverSettings _SETTINGS = new();

    private sealed record GeneratedMap(double[] Heights, CampaignMapGeographyType[] Geography, BiomeType[] Biomes, RiverGenerator.RiverEdges Rivers);

    /// <summary>A map built the way <c>GeneratePerlinNoiseCampaignMap</c> builds one.</summary>
    private static GeneratedMap Generate(long seed)
    {
        FractalBrownianMotion terrain = new(new PerlinNoise(seed)) { Octaves = 7, Persistence = 0.5, Lacunarity = 2.0, Scale = 3.0 / _WIDTH };
        DomainWarpedNoise warped = new(terrain, new PerlinNoise(seed ^ 0x1234), doubleWarp: true) { WarpStrength = 0.15 };
        RidgedNoise ridges = new(new PerlinNoise(seed ^ 0x5678)) { Octaves = 5, Lacunarity = 2.0, Gain = 2.0, Scale = 1.5 / _WIDTH };

        double[] heights = [.. Enumerable.Range(0, _WIDTH * _HEIGHT).Select(index => warped.Sample(index % _WIDTH, index / _WIDTH))];
        double lowest = heights.Min();
        double range = heights.Max() - lowest;
        heights = [.. heights.Select(value => (value - lowest) / range)];

        CampaignMapGeographyType[] geography = new GeographyGenerator(new GeographySettings()).Generate(heights, _WIDTH, _HEIGHT, ridges);
        BiomeType[] biomes = new BiomeGenerator(new BiomeSettings()).Generate(geography, _WIDTH, _HEIGHT, new PerlinNoise(seed ^ 0x9abc), new PerlinNoise(seed ^ 0xdef0), geoOut: geography);

        return new GeneratedMap(heights, geography, biomes, new RiverGenerator(_SETTINGS).Generate(seed, heights, geography, biomes, _WIDTH, _HEIGHT));
    }

    private static Dictionary<RiverEdgeKey, RiverWidth> Edges(RiverGenerator.RiverEdges rivers)
    {
        Dictionary<RiverEdgeKey, RiverWidth> edges = [];

        for (int index = 0; index < rivers.South.Length; index++)
        {
            if (rivers.South[index] != RiverWidth.None)
            {
                edges[new RiverEdgeKey(index % _WIDTH, index / _WIDTH, RiverEdgeSide.South)] = rivers.South[index];
            }

            if (rivers.East[index] != RiverWidth.None)
            {
                edges[new RiverEdgeKey(index % _WIDTH, index / _WIDTH, RiverEdgeSide.East)] = rivers.East[index];
            }
        }

        return edges;
    }

    private static HashSet<Coord> WaterTiles(BiomeType[] biomes)
    {
        return [.. Enumerable.Range(0, biomes.Length).Where(index => biomes[index] is BiomeType.Coastal or BiomeType.Ocean).Select(index => new Coord(index % _WIDTH, index / _WIDTH))];
    }

    [Test, Description("Every generated network passes the rules the Map Editor holds authors to, on a map that wraps or not, so a generated map can be edited and imported like a drawn one.")]
    public void GeneratedRiversPassTheEditorRules([Values] bool wraps)
    {
        CampaignMapGeometry geometry = new(CampaignMapOffsetId: 1, Width: _WIDTH, Height: _HEIGHT, WrapsHorizontally: wraps, WrapsVertically: wraps);

        for (long seed = 1; seed <= 10; seed++)
        {
            GeneratedMap map = Generate(seed);
            Dictionary<RiverEdgeKey, RiverWidth> edges = Edges(map.Rivers);

            Assert.That(edges, Is.Not.Empty, $"Seed {seed}.");
            Assert.That(RiverNetworkRules.Validate(edges, geometry, WaterTiles(map.Biomes)), Is.Empty, $"Seed {seed}.");
        }
    }

    [Test, Description("About one river rises for every forty land tiles: some sources are lost to spacing or the coast being too near, but never more rise than that.")]
    public void RiverCountFollowsTheLand()
    {
        for (long seed = 1; seed <= 10; seed++)
        {
            GeneratedMap map = Generate(seed);
            double target = map.Biomes.Count(biome => biome is not (BiomeType.Coastal or BiomeType.Ocean)) / (double)_SETTINGS.LandTilesPerRiver;

            Assert.That(CountSources(Edges(map.Rivers).Keys), Is.InRange(target * 0.4, Math.Round(target)), $"Seed {seed}.");
        }
    }

    /// <summary>The corners where exactly one river edge ends and no other meets it, less those at the sea, which are the river mouths.</summary>
    private static int CountSources(IEnumerable<RiverEdgeKey> edges)
    {
        Dictionary<(int X, int Y), int> edgesAtCorner = [];

        foreach (RiverEdgeKey edge in edges)
        {
            (int X, int Y)[] corners = edge.Side == RiverEdgeSide.South ? [(edge.X, edge.Y + 1), (edge.X + 1, edge.Y + 1)] : [(edge.X + 1, edge.Y), (edge.X + 1, edge.Y + 1)];

            foreach ((int X, int Y) corner in corners)
            {
                edgesAtCorner[corner] = edgesAtCorner.GetValueOrDefault(corner) + 1;
            }
        }

        int ends = edgesAtCorner.Values.Count(count => count == 1);
        int rivers = CountNetworks(edges);

        // A network of one river has two ends, a source and a mouth; each tributary adds one more end, its source.
        return ends - rivers;
    }

    private static int CountNetworks(IEnumerable<RiverEdgeKey> edges)
    {
        Dictionary<(int X, int Y), (int X, int Y)> parents = [];

        (int X, int Y) Find((int X, int Y) corner)
        {
            while (parents.TryGetValue(corner, out (int X, int Y) parent) && parent != corner)
            {
                corner = parent;
            }

            return corner;
        }

        foreach (RiverEdgeKey edge in edges)
        {
            (int X, int Y) first = edge.Side == RiverEdgeSide.South ? (edge.X, edge.Y + 1) : (edge.X + 1, edge.Y);
            (int X, int Y) second = (edge.X + 1, edge.Y + 1);

            parents.TryAdd(first, first);
            parents.TryAdd(second, second);
            parents[Find(first)] = Find(second);
        }

        return parents.Keys.Select(Find).Distinct().Count();
    }

    [Test, Description("Rivers that gather enough tributaries run Large down to the sea, so generated maps carry both widths.")]
    public void LargeRiversGatherDownstream()
    {
        RiverWidth[] widths = [.. Enumerable.Range(1, 10).SelectMany(seed => Edges(Generate(seed).Rivers).Values)];

        Assert.That(widths, Does.Contain(RiverWidth.Medium).And.Contain(RiverWidth.Large));
        Assert.That(widths.Count(width => width == RiverWidth.Large) / (double)widths.Length, Is.LessThan(0.5));
    }

    [Test, Description("The same seed always lays the same rivers, so a generated map can be reproduced from its seed.")]
    public void SameSeedGivesTheSameRivers()
    {
        Dictionary<RiverEdgeKey, RiverWidth> first = Edges(Generate(3).Rivers);
        Dictionary<RiverEdgeKey, RiverWidth> again = Edges(Generate(3).Rivers);

        Assert.That(again, Is.EquivalentTo(first));
        Assert.That(Edges(Generate(4).Rivers), Is.Not.EquivalentTo(first));
    }

    /// <summary>A square island of hills rising to its middle, ringed by sea, with every land tile given one biome.</summary>
    private static RiverGenerator.RiverEdges Island(BiomeType landBiome)
    {
        const int size = 30;
        double[] heights = new double[size * size];
        CampaignMapGeographyType[] geography = new CampaignMapGeographyType[size * size];
        BiomeType[] biomes = new BiomeType[size * size];

        for (int index = 0; index < heights.Length; index++)
        {
            int fromEdge = Math.Min(Math.Min(index % size, size - 1 - (index % size)), Math.Min(index / size, size - 1 - (index / size)));
            bool isSea = fromEdge < 3;

            heights[index] = fromEdge / (double)(size / 2);
            geography[index] = isSea ? CampaignMapGeographyType.ShallowWater : CampaignMapGeographyType.Hilly;
            biomes[index] = isSea ? BiomeType.Coastal : landBiome;
        }

        return new RiverGenerator(_SETTINGS).Generate(1, heights, geography, biomes, size, size);
    }

    [TestCase(BiomeType.Desert, Description = "No river rises in Desert, so a desert island stays dry.")]
    [TestCase(BiomeType.Ice, Description = "No river rises in Ice, so an ice island stays dry.")]
    public void NoRiverRisesInDesertOrIce(BiomeType biome)
    {
        RiverGenerator.RiverEdges rivers = Island(biome);

        Assert.That(rivers.South.Concat(rivers.East), Is.All.EqualTo(RiverWidth.None));
    }

    [Test, Description("A hilly island of a biome that allows sources does grow rivers, which is what makes the desert and ice cases meaningful.")]
    public void GrasslandIslandHasRivers()
    {
        RiverGenerator.RiverEdges rivers = Island(BiomeType.Grassland);

        Assert.That(rivers.South.Concat(rivers.East), Has.Some.Not.EqualTo(RiverWidth.None));
    }

    [Test, Description("A map too small to have a corner with tiles all round it has no rivers rather than failing to generate.")]
    public void TinyMapHasNoRivers()
    {
        RiverGenerator.RiverEdges rivers = new RiverGenerator(_SETTINGS).Generate(1, [0.5, 0.5, 0.5, 0.5], [.. Enumerable.Repeat(CampaignMapGeographyType.Hilly, 4)], [.. Enumerable.Repeat(BiomeType.Grassland, 4)], 2, 2);

        Assert.That(rivers.South.Concat(rivers.East), Is.All.EqualTo(RiverWidth.None));
    }
}
