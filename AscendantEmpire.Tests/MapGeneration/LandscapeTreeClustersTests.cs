using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for the small clusters of trees on open ground.
/// </summary>
/// <remarks>
/// Most tests read a wide stretch of one biome cell by cell, as clusters only show their shape and spread over many squares.
/// </remarks>
[TestFixture]
internal class LandscapeTreeClustersTests
{
    private const long _SEED = 11;
    private const int _INNER = 14;
    private const int _AREA = 240;

    private static readonly CampaignMapGeometry _OPEN = new(CampaignMapOffsetId: 1, Width: 20, Height: 20, WrapsHorizontally: false, WrapsVertically: false);

    private static bool[,] ReadArea(BiomeType biome)
    {
        bool[,] trees = new bool[_AREA, _AREA];

        for (int y = 0; y < _AREA; y++)
        {
            for (int x = 0; x < _AREA; x++)
            {
                trees[x, y] = LandscapeTreeClusters.HasTree(_SEED, x, y, _INNER, _OPEN, biome);
            }
        }

        return trees;
    }

    /// <summary>
    /// The sizes of the groups of trees in the area, counting trees that touch at a corner as one group.
    /// </summary>
    private static List<int> GetClusterSizes(bool[,] trees)
    {
        bool[,] seen = new bool[_AREA, _AREA];
        List<int> sizes = [];

        for (int y = 0; y < _AREA; y++)
        {
            for (int x = 0; x < _AREA; x++)
            {
                if (!trees[x, y] || seen[x, y])
                {
                    continue;
                }

                int size = 0;
                Stack<(int X, int Y)> toVisit = new([(x, y)]);
                seen[x, y] = true;

                while (toVisit.TryPop(out (int X, int Y) cell))
                {
                    size++;

                    for (int nearY = cell.Y - 1; nearY <= cell.Y + 1; nearY++)
                    {
                        for (int nearX = cell.X - 1; nearX <= cell.X + 1; nearX++)
                        {
                            if (nearX >= 0 && nearY >= 0 && nearX < _AREA && nearY < _AREA && trees[nearX, nearY] && !seen[nearX, nearY])
                            {
                                seen[nearX, nearY] = true;
                                toVisit.Push((nearX, nearY));
                            }
                        }
                    }
                }

                sizes.Add(size);
            }
        }

        return sizes;
    }

    private static double GetShare(bool[,] trees)
    {
        return trees.Cast<bool>().Count(isTree => isTree) / (double)trees.Length;
    }

    [TestCase(BiomeType.Desert)]
    [TestCase(BiomeType.Ice)]
    [TestCase(BiomeType.Coastal)]
    [TestCase(BiomeType.Ocean)]
    [TestCase(BiomeType.Forest, Description = "Wooded biomes take their trees from timber instead.")]
    public void BarrenAndWoodedBiomesHoldNoClusters(BiomeType biome)
    {
        Assert.That(ReadArea(biome).Cast<bool>(), Has.None.True);
    }

    [TestCase(BiomeType.Grassland, 4, 10)]
    [TestCase(BiomeType.Arid, 1, 3)]
    [TestCase(BiomeType.Tundra, 1, 6)]
    public void ClustersKeepToTheirBiomesSizes(BiomeType biome, int smallest, int largest)
    {
        List<int> sizes = GetClusterSizes(ReadArea(biome));
        int withinRange = sizes.Count(size => size >= smallest && size <= largest);

        // Two clusters from neighbouring squares can now and then touch, and read as one.
        Assert.That(withinRange / (double)sizes.Count, Is.GreaterThan(0.9), () => $"Sizes: {string.Join(", ", sizes.Order())}");
    }

    [Test, Description("Tundra mostly has a lone tree or a few, with now and then a larger stand.")]
    public void TundraHasAnOccasionalLargerStand()
    {
        List<int> sizes = GetClusterSizes(ReadArea(BiomeType.Tundra));

        Assert.That(sizes.Count(size => size > 3), Is.Positive);
        Assert.That(sizes.Count(size => size <= 3), Is.GreaterThan(sizes.Count(size => size > 3) * 2));
    }

    [Test, Description("Grassland has copses now and then, while Arid and Tundra have trees only rarely.")]
    public void GrasslandIsTheMostWooded()
    {
        double grassland = GetShare(ReadArea(BiomeType.Grassland));

        Assert.That(grassland, Is.InRange(0.005, 0.05));
        Assert.That(GetShare(ReadArea(BiomeType.Arid)), Is.Positive.And.LessThan(grassland / 3));
        Assert.That(GetShare(ReadArea(BiomeType.Tundra)), Is.Positive.And.LessThan(grassland / 3));
    }

    [Test, Description("A cluster that runs into barren ground stops at its edge.")]
    public void AClusterStopsAtBarrenGround()
    {
        bool[,] grassland = ReadArea(BiomeType.Grassland);
        int treesOnTheLeft = 0;

        for (int y = 0; y < _AREA; y++)
        {
            for (int x = 0; x < _AREA; x++)
            {
                BiomeType biome = x < _AREA / 2 ? BiomeType.Grassland : BiomeType.Desert;
                bool hasTree = LandscapeTreeClusters.HasTree(_SEED, x, y, _INNER, _OPEN, biome);

                Assert.That(hasTree, Is.EqualTo(biome == BiomeType.Grassland && grassland[x, y]));
                treesOnTheLeft += hasTree ? 1 : 0;
            }
        }

        Assert.That(treesOnTheLeft, Is.Positive);
    }

    [Test, Description("Clusters hold no timber, so a felled neighbour does not thin them.")]
    public void ClustersIgnoreTimber()
    {
        CampaignMapGeometry geometry = new(CampaignMapOffsetId: 1, Width: 4, Height: 3, WrapsHorizontally: false, WrapsVertically: false);
        BiomeType[] biomes = [.. Enumerable.Repeat(BiomeType.Grassland, 51 * 51)];
        BattleMapBiomeType[] plain = [.. Enumerable.Repeat(BattleMapBiomeType.Grassland, 51 * 51)];

        bool[] Place(double coverage)
        {
            Dictionary<Coord, TreeCover> cover = Enumerable.Range(0, 12).ToDictionary(position => new Coord(position % 4, position / 4), _ => new TreeCover(BiomeType.Forest, coverage));

            return LandscapeTrees.Place(_SEED, 51, new Coord(1, 1), geometry, biomes, plain, cover);
        }

        Assert.That(Place(0), Has.Some.True);
        Assert.That(Place(0), Is.EqualTo(Place(1)));
    }

    [TestCase(14, Description = "A map whose width is not a whole number of squares, so the last one is short.")]
    [TestCase(1, Description = "A map one tile across, so the landscape wraps every few squares.")]
    public void ClustersWrapWithTheMap(int width)
    {
        CampaignMapGeometry wrapping = new(CampaignMapOffsetId: 1, Width: width, Height: width, WrapsHorizontally: true, WrapsVertically: true);
        int period = width * _INNER;

        for (int y = 0; y < period; y++)
        {
            for (int x = 0; x < period; x++)
            {
                bool hasTree = LandscapeTreeClusters.HasTree(_SEED, x, y, _INNER, wrapping, BiomeType.Grassland);

                Assert.That(LandscapeTreeClusters.HasTree(_SEED, x - period, y + period, _INNER, wrapping, BiomeType.Grassland), Is.EqualTo(hasTree));
            }
        }
    }

    [Test, Description("Two Battle Maps showing the same open ground agree about its trees.")]
    public void NeighbouringMapsAgreeAboutTheirClusters()
    {
        const int size = 51;
        const int inner = 47;
        const int shared = 4;
        CampaignMapGeometry geometry = new(CampaignMapOffsetId: 1, Width: 4, Height: 3, WrapsHorizontally: false, WrapsVertically: false);
        BiomeType[] biomes = [.. Enumerable.Repeat(BiomeType.Grassland, size * size)];
        BattleMapBiomeType[] plain = [.. Enumerable.Repeat(BattleMapBiomeType.Grassland, size * size)];
        Dictionary<Coord, TreeCover> noCover = [];

        bool[] west = LandscapeTrees.Place(_SEED, size, new Coord(1, 1), geometry, biomes, plain, noCover);
        bool[] east = LandscapeTrees.Place(_SEED, size, new Coord(2, 1), geometry, biomes, plain, noCover);

        bool[] Shared(bool[] trees, int firstColumn) => [.. trees.Where((_, position) => position % size >= firstColumn && position % size < firstColumn + shared)];

        Assert.That(Shared(west, inner), Is.EqualTo(Shared(east, 0)));
    }
}
