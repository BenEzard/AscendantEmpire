using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for where trees stand on a Battle Map, given the timber on the campaign tiles around it.
/// </summary>
[TestFixture]
internal class LandscapeTreesTests
{
    private const long _SEED = 11;
    private const int _SIZE = 18;
    private const int _INNER = 14;
    private const int _SHARED_TILES = 4;

    private static readonly Coord _CENTRE = new(1, 1);

    private static CampaignMapGeometry Geometry(int width = 4, int height = 3, bool wraps = false)
    {
        return new CampaignMapGeometry(CampaignMapOffsetId: 1, Width: width, Height: height, WrapsHorizontally: wraps, WrapsVertically: wraps);
    }

    private static Dictionary<Coord, TreeCover> CoverEverywhere(CampaignMapGeometry geometry, BiomeType biome, double coverage)
    {
        return Enumerable.Range(0, geometry.Width * geometry.Height)
            .ToDictionary(position => new Coord(position % geometry.Width, position / geometry.Width), _ => new TreeCover(biome, coverage));
    }

    private static BiomeType[] Biomes(BiomeType biome, int size = _SIZE)
    {
        return [.. Enumerable.Repeat(biome, size * size)];
    }

    private static BattleMapBiomeType[] Plain(BiomeType biome, int size = _SIZE)
    {
        return [.. Enumerable.Repeat(LandscapeSubBiomes.GetPlain(biome), size * size)];
    }

    /// <summary>
    /// A Battle Map of one biome, on a campaign map of that same biome with the same timber everywhere.
    /// </summary>
    private static bool[] PlaceUniform(double coverage, BiomeType biome = BiomeType.Forest, int size = _SIZE, Coord? centre = null, CampaignMapGeometry? geometry = null)
    {
        CampaignMapGeometry map = geometry ?? Geometry();

        return LandscapeTrees.Place(_SEED, size, centre ?? _CENTRE, map, Biomes(biome, size), Plain(biome, size), CoverEverywhere(map, biome, coverage));
    }

    /// <summary>
    /// The columns from <paramref name="firstColumn"/> that a Battle Map shares with its neighbour, row by row.
    /// </summary>
    private static bool[] SharedColumns(bool[] trees, int firstColumn)
    {
        return [.. trees.Where((_, position) => position % _SIZE >= firstColumn && position % _SIZE < firstColumn + _SHARED_TILES)];
    }

    /// <summary>
    /// Forest all over the Battle Map of a Grassland tile, with Forest campaign tiles to its west and east.
    /// </summary>
    private static bool[] PlaceBetweenForests(double westCoverage, double eastCoverage)
    {
        CampaignMapGeometry geometry = Geometry();
        Dictionary<Coord, TreeCover> cover = CoverEverywhere(geometry, BiomeType.Grassland, 0);
        cover[new Coord(0, 1)] = new TreeCover(BiomeType.Forest, westCoverage);
        cover[new Coord(2, 1)] = new TreeCover(BiomeType.Forest, eastCoverage);

        return LandscapeTrees.Place(_SEED, _SIZE, _CENTRE, geometry, Biomes(BiomeType.Forest), Plain(BiomeType.Forest), cover);
    }

    private static int PositionOf(int x, int y)
    {
        return (y * _SIZE) + x;
    }

    [Test, Description("Land felled bare has no trees left on it.")]
    public void NoTimberMeansNoTrees()
    {
        Assert.That(PlaceUniform(coverage: 0), Has.None.True);
    }

    [Test, Description("A tile holding all the timber it can has a tree on every wooded tile, the border included.")]
    public void FullTimberPutsATreeOnEveryWoodedTile()
    {
        Assert.That(PlaceUniform(coverage: 1), Is.All.True);
    }

    [Test, Description("Timber can be left above its ceiling, which is no more than a full forest.")]
    public void TimberAboveItsCeilingCountsAsFull()
    {
        Assert.That(PlaceUniform(coverage: 1.6), Is.EqualTo(PlaceUniform(coverage: 1)));
    }

    [Test, Description("The share of tiles with a tree follows the share of timber left, so a player can read felling off the map.")]
    public void TreesStandInProportionToTimber()
    {
        bool[] trees = PlaceUniform(coverage: 0.4, size: 51);

        Assert.That(trees.Count(isTree => isTree) / (double)trees.Length, Is.EqualTo(0.4).Within(0.05));
    }

    [Test, Description("Felling thins the same forest rather than moving its trees about, so regrowth brings the same ones back.")]
    public void FellingOnlyRemovesTrees()
    {
        bool[] before = PlaceUniform(coverage: 0.7);
        bool[] after = PlaceUniform(coverage: 0.3);

        Assert.That(after.Where((isTree, position) => isTree && !before[position]), Is.Empty);
        Assert.That(after.Count(isTree => isTree), Is.LessThan(before.Count(isTree => isTree)));
    }

    [TestCase(BiomeType.Coastal, Description = "Shallow water and riverbeds hold no trees.")]
    [TestCase(BiomeType.Ocean, Description = "Deep water holds no trees.")]
    [TestCase(BiomeType.Desert, Description = "Desert holds no trees.")]
    [TestCase(BiomeType.Ice, Description = "Ice holds no trees.")]
    public void BarrenBiomesHoldNoTrees(BiomeType biome)
    {
        Assert.That(PlaceUniform(coverage: 1, biome: biome), Has.None.True);
    }

    [Test, Description("Two Battle Maps showing the same ground agree about its trees, or a forest would change on crossing the border.")]
    public void NeighbouringMapsAgreeAboutTheirSharedTiles()
    {
        bool[] west = PlaceUniform(coverage: 0.5, centre: new Coord(1, 1));
        bool[] east = PlaceUniform(coverage: 0.5, centre: new Coord(2, 1));

        Assert.That(SharedColumns(west, _INNER), Is.EqualTo(SharedColumns(east, 0)));
    }

    [Test, Description("Battle Maps either side of a wrapping edge agree too.")]
    public void MapsAgreeAcrossAWrap()
    {
        CampaignMapGeometry wrapping = Geometry(wraps: true);
        bool[] lastColumn = PlaceUniform(coverage: 0.5, centre: new Coord(3, 1), geometry: wrapping);
        bool[] firstColumn = PlaceUniform(coverage: 0.5, centre: new Coord(0, 1), geometry: wrapping);

        Assert.That(SharedColumns(lastColumn, _INNER), Is.EqualTo(SharedColumns(firstColumn, 0)));
    }

    [Test, Description("On a map so small that a tile is its own neighbour, the Battle Map's two edges are the same ground.")]
    public void ATinyWrappingMapStillAgreesWithItself()
    {
        bool[] trees = PlaceUniform(coverage: 0.5, centre: new Coord(0, 0), geometry: Geometry(width: 1, height: 1, wraps: true));

        Assert.That(SharedColumns(trees, _INNER), Is.EqualTo(SharedColumns(trees, 0)));
    }

    [Test, Description("A forest only one of two neighbouring maps can see is too far off to count, or a repaint could leave them disagreeing about the ground they share.")]
    public void MapsAgreeWhenOnlyOneCanSeeTheForest()
    {
        CampaignMapGeometry geometry = Geometry(width: 5, height: 5);
        Dictionary<Coord, TreeCover> cover = CoverEverywhere(geometry, BiomeType.Grassland, 0);
        cover[new Coord(3, 1)] = new TreeCover(BiomeType.Forest, 1);

        bool[] west = LandscapeTrees.Place(_SEED, _SIZE, new Coord(1, 1), geometry, Biomes(BiomeType.Forest), Plain(BiomeType.Forest), cover);
        bool[] east = LandscapeTrees.Place(_SEED, _SIZE, new Coord(2, 1), geometry, Biomes(BiomeType.Forest), Plain(BiomeType.Forest), cover);

        Assert.That(SharedColumns(west, _INNER), Is.EqualTo(SharedColumns(east, 0)));
        Assert.That(east, Has.Some.True, "The forest still reaches the ground beside it.");
    }

    [Test, Description("Across a wrapping edge each side keeps its own tile's timber, as distance is measured over the edge and not back across the map.")]
    public void TimberIsMeasuredAcrossAWrap()
    {
        CampaignMapGeometry wrapping = Geometry(wraps: true);
        Dictionary<Coord, TreeCover> cover = CoverEverywhere(wrapping, BiomeType.Forest, 0);

        for (int y = 0; y < wrapping.Height; y++)
        {
            cover[new Coord(3, y)] = new TreeCover(BiomeType.Forest, 1);
        }

        bool[] lastColumn = LandscapeTrees.Place(_SEED, _SIZE, new Coord(3, 1), wrapping, Biomes(BiomeType.Forest), Plain(BiomeType.Forest), cover);
        bool[] firstColumn = LandscapeTrees.Place(_SEED, _SIZE, new Coord(0, 1), wrapping, Biomes(BiomeType.Forest), Plain(BiomeType.Forest), cover);
        bool[] expected = [.. Enumerable.Range(0, _SIZE * _SHARED_TILES).Select(position => position % _SHARED_TILES < _SHARED_TILES / 2)];

        Assert.That(SharedColumns(lastColumn, _INNER), Is.EqualTo(expected));
        Assert.That(SharedColumns(firstColumn, 0), Is.EqualTo(expected));
    }

    [Test, Description("Maps that touch only at a corner agree about it, though each tile around it holds a different amount of timber.")]
    public void DiagonalMapsAgreeAboutTheirSharedCorner()
    {
        CampaignMapGeometry geometry = Geometry(width: 4, height: 4);
        Dictionary<Coord, TreeCover> cover = CoverEverywhere(geometry, BiomeType.Forest, 0)
            .ToDictionary(pair => pair.Key, pair => new TreeCover(BiomeType.Forest, ((pair.Key.X * 3) + pair.Key.Y) % 5 / 4.0));

        bool[] upperLeft = LandscapeTrees.Place(_SEED, _SIZE, new Coord(1, 1), geometry, Biomes(BiomeType.Forest), Plain(BiomeType.Forest), cover);
        bool[] lowerRight = LandscapeTrees.Place(_SEED, _SIZE, new Coord(2, 2), geometry, Biomes(BiomeType.Forest), Plain(BiomeType.Forest), cover);

        Assert.That(
            SharedColumns(upperLeft, _INNER).Skip(_INNER * _SHARED_TILES),
            Is.EqualTo(SharedColumns(lowerRight, 0).Take(_SHARED_TILES * _SHARED_TILES)));
    }

    [TestCase(2, 2, 1, 0, 0, 1, Description = "A tile as near to the forest above as to the one on its left follows the one above.")]
    [TestCase(25, 25, 0, 1, 2, 1, Description = "A tile midway between forests on its left and right follows the one on its left.")]
    public void TiesGoToTheLowerRowThenTheLowerColumn(int x, int y, int winnerX, int winnerY, int loserX, int loserY)
    {
        // An odd inner size, so that a tile lies exactly midway.
        const int size = 51;

        bool HasTree(double winnerCoverage, double loserCoverage)
        {
            CampaignMapGeometry geometry = Geometry();
            Dictionary<Coord, TreeCover> cover = CoverEverywhere(geometry, BiomeType.Grassland, 0);
            cover[new Coord(winnerX, winnerY)] = new TreeCover(BiomeType.Forest, winnerCoverage);
            cover[new Coord(loserX, loserY)] = new TreeCover(BiomeType.Forest, loserCoverage);

            return LandscapeTrees.Place(_SEED, size, _CENTRE, geometry, Biomes(BiomeType.Forest, size), Plain(BiomeType.Forest, size), cover)[(y * size) + x];
        }

        Assert.That(HasTree(winnerCoverage: 1, loserCoverage: 0), Is.True);
        Assert.That(HasTree(winnerCoverage: 0, loserCoverage: 1), Is.False);
    }

    [TestCase(1, true, Description = "Woods spilling over from a full forest have their trees.")]
    [TestCase(0, false, Description = "Woods spilling over from a felled forest are bare too.")]
    public void SpilledWoodsUseTheNeighboursTimber(double neighbourCoverage, bool isTree)
    {
        Assert.That(PlaceBetweenForests(westCoverage: 0, eastCoverage: neighbourCoverage)[PositionOf(15, 9)], Is.EqualTo(isTree));
    }

    [Test, Description("Between two forests, each side's trees follow the forest they are nearest to.")]
    public void TheNearestMatchingTileDecides()
    {
        bool[] trees = PlaceBetweenForests(westCoverage: 1, eastCoverage: 0);

        Assert.That(trees[PositionOf(3, 9)], Is.True);
        Assert.That(trees[PositionOf(14, 9)], Is.False);
    }

    [Test, Description("Repainting a campaign map can leave a saved Battle Map with woods no tile around it has, which are left bare rather than failing.")]
    public void AWoodedTileWithNoMatchNearbyHasNoTree()
    {
        CampaignMapGeometry geometry = Geometry();

        bool[] trees = LandscapeTrees.Place(_SEED, _SIZE, _CENTRE, geometry, Biomes(BiomeType.Jungle), Plain(BiomeType.Jungle), CoverEverywhere(geometry, BiomeType.Forest, 1));

        Assert.That(trees, Has.None.True);
    }

    [Test, Description("A list of biomes that does not fill the map is a caller's mistake, and would put trees on the wrong tiles.")]
    public void BiomesMustFillTheMap()
    {
        CampaignMapGeometry geometry = Geometry();
        BiomeType[] oneShort = [.. Biomes(BiomeType.Forest).Skip(1)];

        Assert.That(
            () => LandscapeTrees.Place(_SEED, _SIZE, _CENTRE, geometry, oneShort, Plain(BiomeType.Forest), CoverEverywhere(geometry, BiomeType.Forest, 1)),
            Throws.ArgumentException);
    }

    [Test, Description("Ground cover that does not match the biomes tile for tile is a caller's mistake, and would clear trees from the wrong tiles.")]
    public void GroundCoverMustFillTheMap()
    {
        CampaignMapGeometry geometry = Geometry();
        BattleMapBiomeType[] oneShort = [.. Plain(BiomeType.Forest).Skip(1)];

        Assert.That(
            () => LandscapeTrees.Place(_SEED, _SIZE, _CENTRE, geometry, Biomes(BiomeType.Forest), oneShort, CoverEverywhere(geometry, BiomeType.Forest, 1)),
            Throws.ArgumentException);
    }

    [Test, Description("A Clearing stands in a forest with full timber but holds no trees, while the forest around it keeps its own.")]
    public void TreelessGroundCoverHasNoTrees()
    {
        CampaignMapGeometry geometry = Geometry();
        BattleMapBiomeType[] cover = Plain(BiomeType.Forest);
        cover[0] = BattleMapBiomeType.Clearing;
        cover[1] = BattleMapBiomeType.Thicket;

        bool[] trees = LandscapeTrees.Place(_SEED, _SIZE, _CENTRE, geometry, Biomes(BiomeType.Forest), cover, CoverEverywhere(geometry, BiomeType.Forest, 1));

        Assert.That(trees[0], Is.False);
        Assert.That(trees[1], Is.True);
    }
}
