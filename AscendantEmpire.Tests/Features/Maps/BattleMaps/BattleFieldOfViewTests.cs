using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Tests for how far a Unit sees on a battle map, and what blocks its view.
/// </summary>
[TestFixture]
internal class BattleFieldOfViewTests
{
    private const int _SIZE = 11;
    private const int _RANGE = 10;

    private static readonly (int X, int Y) _viewer = (0, 5);

    [TestCase(1_000, 3, 0, 3, Description = "Sight is multiplied up to battle tiles.")]
    [TestCase(1_000, 3, 4, 7, Description = "Each level of height adds a tile.")]
    [TestCase(1_000, 3, -2, 3, Description = "Standing below ground takes nothing away.")]
    [TestCase(1_500, 3, 0, 4, Description = "A part tile is rounded down.")]
    [TestCase(0, 3, 0, 0, Description = "No Sight gives no range.")]
    public void RangeMultipliesSightAndAddsHeight(long sightRaw, int multiplier, int altitude, int expected)
    {
        Assert.That(BattleFieldOfView.GetRange(sightRaw, multiplier, altitude), Is.EqualTo(expected));
    }

    [Test, Description("On open level ground a Unit sees the whole square of its range, since a diagonal step counts as one tile.")]
    public void OpenLevelGroundIsSeenToTheFullRange()
    {
        BattleSightGrid grid = BuildGrid();

        int[] expected = [.. AllPositions().Where(position => Math.Abs((position % _SIZE) - 5) <= 3 && Math.Abs((position / _SIZE) - 5) <= 3)];

        Assert.That(BattleFieldOfView.GetSeenPositions(grid, position: At((5, 5)), range: 3), Is.EqualTo(expected));
    }

    [Test, Description("The view stops at the map's edge rather than wrapping round it.")]
    public void TheMapsEdgeCutsTheViewShort()
    {
        IReadOnlyList<int> seen = BattleFieldOfView.GetSeenPositions(BuildGrid(), position: 0, range: 3);

        Assert.That(seen, Has.Count.EqualTo(16));
        Assert.That(seen, Has.All.Matches<int>(position => position % _SIZE <= 3 && position / _SIZE <= 3));
    }

    [Test, Description("A Unit that cannot see anything else still sees the ground it stands on.")]
    public void AUnitAlwaysSeesItsOwnTile()
    {
        Assert.That(BattleFieldOfView.GetSeenPositions(BuildGrid(), At(_viewer), range: 0), Is.EqualTo(new[] { At(_viewer) }));
    }

    [Test, Description("A one-level rise is seen itself, and hides the level ground behind it.")]
    public void ARiseHidesWhatIsBehindIt()
    {
        BattleSightGrid grid = BuildGrid(altitudes: new() { [(3, 5)] = 1 });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Sees(grid, _viewer, (3, 5)), Is.True);
            Assert.That(Sees(grid, _viewer, (4, 5)), Is.False);
            Assert.That(Sees(grid, _viewer, (6, 5)), Is.False);
        }
    }

    [Test, Description("The floor of a hollow is only seen from its edge.")]
    public void AHollowIsHiddenUntilTheEdge()
    {
        Dictionary<(int X, int Y), int> altitudes = AllPositions().ToDictionary(position => (position % _SIZE, position / _SIZE), _ => 1);
        altitudes[(5, 5)] = 0;
        BattleSightGrid grid = BuildGrid(altitudes);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Sees(grid, (2, 5), (5, 5)), Is.False);
            Assert.That(Sees(grid, (4, 5), (5, 5)), Is.True);
        }
    }

    [TestCase(-1, Description = "A level shore never hides shallow water.")]
    [TestCase(-2, Description = "A level shore never hides deep water.")]
    public void WaterIsSeenAsIfLevelWithTheGround(int waterAltitude)
    {
        // A diagonal shore, where the ground beside the line would otherwise hide the nearest water.
        BattleSightGrid grid = BuildGrid(AllPositions()
            .Select(position => (X: position % _SIZE, Y: position / _SIZE))
            .Where(tile => tile.X + tile.Y > 12)
            .ToDictionary(tile => tile, _ => waterAltitude));

        Assert.That(BattleFieldOfView.GetSeenPositions(grid, At((5, 5)), _RANGE), Is.EqualTo(AllPositions()));
    }

    [Test, Description("Ground that rises above the water still hides the water behind it.")]
    public void ARiseHidesTheWaterBehindIt()
    {
        BattleSightGrid grid = BuildGrid(altitudes: new() { [(3, 5)] = 1, [(4, 5)] = -1 });

        Assert.That(Sees(grid, _viewer, (4, 5)), Is.False);
    }

    [Test, Description("A tree is seen itself, and hides the ground behind it.")]
    public void ATreeIsSeenAndHidesWhatIsBehindIt()
    {
        BattleSightGrid grid = BuildGrid(trees: [(3, 5)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Sees(grid, _viewer, (3, 5)), Is.True);
            Assert.That(Sees(grid, _viewer, (6, 5)), Is.False);
        }
    }

    [TestCase(1, true, Description = "From a high hill the view passes over a tree at its foot.")]
    [TestCase(3, false, Description = "Even from a high hill, a tree hides the tile right behind it.")]
    public void AHighHillSeesOverATree(int treeX, bool expected)
    {
        BattleSightGrid grid = BuildGrid(altitudes: new() { [_viewer] = 5 }, trees: [(treeX, 5)]);

        Assert.That(Sees(grid, _viewer, (4, 5)), Is.EqualTo(expected));
    }

    [Test, Description("The tree on a Unit's own tile does not block its view out.")]
    public void AUnitAmongTreesSeesOut()
    {
        Assert.That(Sees(BuildGrid(trees: [_viewer]), _viewer, (6, 5)), Is.True);
    }

    [Test, Description("Deep in a forest a Unit sees only the tiles next to it.")]
    public void AFullForestShowsOnlyAdjacentTiles()
    {
        BattleSightGrid grid = BuildGrid(trees: [.. AllPositions().Select(position => (position % _SIZE, position / _SIZE))]);

        Assert.That(BattleFieldOfView.GetSeenPositions(grid, At((5, 5)), _RANGE), Has.Count.EqualTo(9));
    }

    [TestCase(true, false, true, Description = "A tree on one side of the line leaves the view clear.")]
    [TestCase(false, true, true, Description = "A tree on the other side of the line leaves it clear too.")]
    [TestCase(true, true, false, Description = "Trees on both sides of the line close the gap.")]
    public void ALineBetweenTwoTilesNeedsBothToBlock(bool treeOnOneSide, bool treeOnTheOther, bool expected)
    {
        List<(int X, int Y)> trees = [];

        if (treeOnOneSide)
        {
            trees.Add((1, 5));
        }

        if (treeOnTheOther)
        {
            trees.Add((1, 6));
        }

        Assert.That(Sees(BuildGrid(trees: trees), _viewer, (2, 6)), Is.EqualTo(expected));
    }

    [Test, Description("If one tile can see another, the other can see it back, whatever the ground between them.")]
    public void SightIsMutual()
    {
        Random random = new(1);
        BattleSightGrid grid = new(_SIZE, [.. AllPositions().Select(_ => random.Next(-2, 6))], [.. AllPositions().Select(_ => random.Next(4) == 0)]);

        HashSet<(int From, int To)> sightLines = [.. AllPositions()
            .SelectMany(from => BattleFieldOfView.GetSeenPositions(grid, from, _RANGE).Select(to => (from, to)))];

        Assert.That(sightLines.Where(line => !sightLines.Contains((line.To, line.From))), Is.Empty);
        Assert.That(sightLines, Has.Count.LessThan(_SIZE * _SIZE * _SIZE * _SIZE), "The ground has to block something for this to prove anything.");
    }

    private static IEnumerable<int> AllPositions() => Enumerable.Range(0, _SIZE * _SIZE);

    private static int At((int X, int Y) tile) => (tile.Y * _SIZE) + tile.X;

    private static bool Sees(BattleSightGrid grid, (int X, int Y) from, (int X, int Y) to)
    {
        return BattleFieldOfView.GetSeenPositions(grid, At(from), _RANGE).Contains(At(to));
    }

    private static BattleSightGrid BuildGrid(Dictionary<(int X, int Y), int>? altitudes = null, IReadOnlyCollection<(int X, int Y)>? trees = null)
    {
        int[] gridAltitudes = new int[_SIZE * _SIZE];
        bool[] gridTrees = new bool[_SIZE * _SIZE];

        foreach (((int X, int Y) tile, int altitude) in altitudes ?? [])
        {
            gridAltitudes[At(tile)] = altitude;
        }

        foreach ((int X, int Y) tile in trees ?? [])
        {
            gridTrees[At(tile)] = true;
        }

        return new BattleSightGrid(_SIZE, gridAltitudes, gridTrees);
    }
}
