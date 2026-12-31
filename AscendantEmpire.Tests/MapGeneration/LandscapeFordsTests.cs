using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for where fords lie: rarely, at most two to a stretch of river, only on a Medium river, and the same on every map that shows them.
/// </summary>
internal class LandscapeFordsTests
{
    private const int _SIZE = 51;
    private const int _INNER = _SIZE - (BattleMapGenerator.BORDER_WIDTH * 2);

    /// <summary>The east edge of tile (2, 2), which the fake river follows.</summary>
    private const int _LINE = 3 * _INNER;

    private static readonly NeighbourhoodBuilder _RIVER_MAP = new NeighbourhoodBuilder(width: 5, height: 5, wraps: false).River(2, 2, RiverEdgeSide.East, RiverWidth.Medium);

    /// <summary>A river two cells wide on the line between columns of cells.</summary>
    private static bool IsRiver(int cellX, int cellY)
    {
        return cellX >= _LINE - 1 && cellX < _LINE + 1;
    }

    private static HashSet<(int X, int Y)> FindOnMapOf(long seed, NeighbourhoodBuilder map, int centreX, int centreY, Func<int, int, bool>? isMediumRiver = null)
    {
        int firstCellX = (centreX * _INNER) - BattleMapGenerator.BORDER_WIDTH;
        int firstCellY = (centreY * _INNER) - BattleMapGenerator.BORDER_WIDTH;

        return LandscapeFords.Find(seed, _INNER, map.Build(centreX, centreY), firstCellX, firstCellY, _SIZE, isMediumRiver ?? IsRiver);
    }

    [TestCase(0.0, 2, Description = "The lowest draws give the most fords a tile can have.")]
    [TestCase(LandscapeFords.TWO_FORDS_CHANCE, 1, Description = "Just past the chance of two comes the chance of one.")]
    [TestCase(LandscapeFords.TWO_FORDS_CHANCE + LandscapeFords.ONE_FORD_CHANCE, 0, Description = "Past both chances a tile has no ford.")]
    [TestCase(0.99, 0, Description = "Most tiles have no ford.")]
    public void FordCountFollowsTheDraw(double draw, int expected)
    {
        Assert.That(LandscapeFords.GetFordCount(draw), Is.EqualTo(expected));
    }

    [Test, Description("Only a Medium river has fords, whichever edge it follows, because a Large one cannot be crossed on the campaign map.")]
    public void OnlyMediumRiversHaveFords([Values] RiverWidth river, [Values] RiverEdgeSide side)
    {
        NeighbourhoodBuilder map = new NeighbourhoodBuilder(width: 5, height: 5, wraps: false).River(2, 2, side, river);

        // Every cell would accept a ford, so only the edge's width can rule one out.
        bool hasFord = Enumerable.Range(1, 100).Any(seed => FindOnMapOf(seed, map, 2, 2, isMediumRiver: (_, _) => true).Count > 0);

        Assert.That(hasFord, Is.EqualTo(river == RiverWidth.Medium));
    }

    [Test, Description("A stretch of river has a ford about one time in eight, always on the river and well away from the stretch's corners.")]
    public void FordsAreRareOnTheRiverAndMidStretch()
    {
        long[] seeds = [.. Enumerable.Range(1, 1000).Select(seed => (long)seed)];
        HashSet<(int X, int Y)>[] fords = [.. seeds.Select(seed => FindOnMapOf(seed, _RIVER_MAP, 2, 2))];

        Assert.That(fords.Count(found => found.Count > 0) / (double)seeds.Length, Is.InRange(0.09, 0.17));
        Assert.That(fords.SelectMany(found => found), Has.All.Matches<(int X, int Y)>(cell => IsRiver(cell.X, cell.Y)));
        Assert.That(
            fords.SelectMany(found => found),
            Has.All.Matches<(int X, int Y)>(cell => cell.Y >= (2 * _INNER) + BattleMapGenerator.BORDER_WIDTH && cell.Y < (3 * _INNER) - BattleMapGenerator.BORDER_WIDTH));
    }

    [Test, Description("The maps either side of the river agree about every ford they both show.")]
    public void MapsEitherSideAgree()
    {
        int sharedFirst = _LINE - BattleMapGenerator.BORDER_WIDTH;
        int sharedLast = _LINE + BattleMapGenerator.BORDER_WIDTH;

        for (long seed = 1; seed <= 300; seed++)
        {
            (int X, int Y)[] west = [.. FindOnMapOf(seed, _RIVER_MAP, 2, 2).Where(cell => cell.X >= sharedFirst && cell.X < sharedLast).Order()];
            (int X, int Y)[] east = [.. FindOnMapOf(seed, _RIVER_MAP, 3, 2).Where(cell => cell.X >= sharedFirst && cell.X < sharedLast).Order()];

            Assert.That(east, Is.EqualTo(west), $"Seed {seed}.");
        }
    }
}
