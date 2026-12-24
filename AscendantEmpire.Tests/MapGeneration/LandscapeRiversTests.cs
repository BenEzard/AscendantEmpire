using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for where campaign rivers fall on the landscape, and how wide and deep they are there.
/// </summary>
/// <remarks>
/// Each river is laid on the edges of tile (2, 2) of a small map. Cells are numbered across the whole map, so that tile's east edge is the line between cell columns
/// <c>3 * inner - 1</c> and <c>3 * inner</c>.
/// </remarks>
[TestFixture(47)]
[TestFixture(14)]
internal class LandscapeRiversTests(int inner)
{
    private const int _SEED_COUNT = 50;

    private static IEnumerable<long> Seeds => Enumerable.Range(1, _SEED_COUNT).Select(seed => (long)seed);

    private static NeighbourhoodBuilder Map()
    {
        return new NeighbourhoodBuilder(width: 5, height: 5, wraps: false);
    }

    /// <summary>Every river cell within a few cells of tile (2, 2), with its depth.</summary>
    private Dictionary<(int X, int Y), int> RiverCells(LandscapeRivers rivers)
    {
        Dictionary<(int X, int Y), int> cells = [];

        for (int y = (2 * inner) - 6; y < (3 * inner) + 6; y++)
        {
            for (int x = (2 * inner) - 6; x < (3 * inner) + 6; x++)
            {
                if (rivers.GetDepth(x, y) is int depth)
                {
                    cells[(x, y)] = depth;
                }
            }
        }

        return cells;
    }

    private static IEnumerable<(int X, int Y)> Adjacent((int X, int Y) cell)
    {
        return [(cell.X - 1, cell.Y), (cell.X + 1, cell.Y), (cell.X, cell.Y - 1), (cell.X, cell.Y + 1)];
    }

    private static bool IsUnbroken(IReadOnlyCollection<(int X, int Y)> cells)
    {
        HashSet<(int X, int Y)> unreached = [.. cells];
        Queue<(int X, int Y)> queue = new();

        queue.Enqueue(cells.First());
        unreached.Remove(cells.First());

        while (queue.TryDequeue(out (int X, int Y) cell))
        {
            foreach ((int X, int Y) next in Adjacent(cell).Where(unreached.Remove))
            {
                queue.Enqueue(next);
            }
        }

        return unreached.Count == 0;
    }

    [Test, Description("A Medium river is shallow all the way across and two tiles wide nearly everywhere, narrowing to one only briefly where it bends.")]
    public void MediumRiverIsMostlyTwoWide()
    {
        CampaignNeighbourhood neighbourhood = Map().River(2, 2, RiverEdgeSide.East, RiverWidth.Medium).Build(2, 2);
        List<int> widths = [];

        foreach (long seed in Seeds)
        {
            Dictionary<(int X, int Y), int> cells = RiverCells(new LandscapeRivers(seed, inner, neighbourhood));

            for (int y = 2 * inner; y < 3 * inner; y++)
            {
                int width = cells.Keys.Count(cell => cell.Y == y);

                Assert.That(width, Is.InRange(1, 2), $"Seed {seed}, row {y}.");
                widths.Add(width);
            }

            Assert.That(cells.Values, Is.All.EqualTo(-1));
        }

        Assert.That(widths.Count(width => width == 2) / (double)widths.Count, Is.InRange(0.8, 0.99));
    }

    /// <summary>The depths across one row of a Large river up the east edge of tile (2, 2), west to east.</summary>
    private int[] LargeRiverRow(long seed, CampaignNeighbourhood neighbourhood, int y)
    {
        LandscapeRivers rivers = new(seed, inner, neighbourhood);

        return [.. Enumerable.Range((3 * inner) - 4, 8).Select(x => rivers.GetDepth(x, y)).OfType<int>()];
    }

    [Test, Description("A Large river is three or four tiles wide: a deep channel between shallow edges along some edges, and deep from bank to bank along the rest.")]
    public void LargeRiverIsThreeOrFourWide()
    {
        CampaignNeighbourhood neighbourhood = Map().River(2, 2, RiverEdgeSide.East, RiverWidth.Large).Build(2, 2);
        HashSet<int> widthsSeen = [];
        HashSet<bool> shallowsSeen = [];

        foreach (long seed in Seeds)
        {
            bool hasShallows = LargeRiverRow(seed, neighbourhood, (2 * inner) + (inner / 2)).Contains(-1);

            for (int y = 2 * inner; y < 3 * inner; y++)
            {
                int[] depths = LargeRiverRow(seed, neighbourhood, y);

                Assert.That(depths, Has.Length.InRange(3, 4), $"Seed {seed}, row {y}.");
                Assert.That(depths[0], Is.EqualTo(hasShallows ? -1 : -2), $"Seed {seed}, row {y}.");
                Assert.That(depths[^1], Is.EqualTo(hasShallows ? -1 : -2), $"Seed {seed}, row {y}.");
                Assert.That(depths[1..^1], Is.All.EqualTo(-2), $"Seed {seed}, row {y}.");
                widthsSeen.Add(depths.Length);
            }

            shallowsSeen.Add(hasShallows);
        }

        Assert.That(widthsSeen, Is.EquivalentTo(new[] { 3, 4 }));
        Assert.That(shallowsSeen, Is.EquivalentTo(new[] { true, false }));
    }

    [Test, Description("About three Large river edges in ten have shallows beside the channel, so most go straight from deep water to land.")]
    public void LargeRiverShallowsAreTheMinority()
    {
        CampaignNeighbourhood neighbourhood = Map().River(2, 2, RiverEdgeSide.East, RiverWidth.Large).Build(2, 2);
        const int seedCount = 1000;

        int withShallows = Enumerable.Range(1, seedCount).Count(seed => LargeRiverRow(seed, neighbourhood, (2 * inner) + (inner / 2)).Contains(-1));

        Assert.That(withShallows / (double)seedCount, Is.InRange(LandscapeRivers.SHALLOWS_CHANCE - 0.05, LandscapeRivers.SHALLOWS_CHANCE + 0.05));
    }

    [Test, Description("A Medium river never reaches the outermost row of the border, so whoever crosses it always starts on dry land.")]
    public void MediumRiverLeavesAFarBank()
    {
        CampaignNeighbourhood neighbourhood = Map().River(2, 2, RiverEdgeSide.East, RiverWidth.Medium).Build(2, 2);

        foreach (long seed in Seeds)
        {
            IEnumerable<int> columns = RiverCells(new LandscapeRivers(seed, inner, neighbourhood)).Keys.Select(cell => cell.X);

            Assert.That(columns, Is.All.InRange((3 * inner) - 1, 3 * inner), $"Seed {seed}.");
        }
    }

    [TestCase(RiverWidth.Medium, Description = "A Medium river has no gaps along a straight or round a corner, so it cannot be crossed dry-shod.")]
    [TestCase(RiverWidth.Large, Description = "A Large river and its deep channel have no gaps, so a boat can follow it and nobody can wade it.")]
    public void RiverIsUnbroken(RiverWidth width)
    {
        CampaignNeighbourhood straight = Map().River(2, 1, RiverEdgeSide.East, width).River(2, 2, RiverEdgeSide.East, width).Build(2, 2);
        CampaignNeighbourhood corner = Map().River(2, 2, RiverEdgeSide.East, width).River(2, 2, RiverEdgeSide.South, width).Build(2, 2);

        foreach (CampaignNeighbourhood neighbourhood in (CampaignNeighbourhood[])[straight, corner])
        {
            foreach (long seed in Seeds)
            {
                Dictionary<(int X, int Y), int> cells = RiverCells(new LandscapeRivers(seed, inner, neighbourhood));
                int deepest = cells.Values.Min();

                Assert.That(IsUnbroken(cells.Keys), Is.True, $"Seed {seed}, whole river.");
                Assert.That(IsUnbroken([.. cells.Where(cell => cell.Value == deepest).Select(cell => cell.Key)]), Is.True, $"Seed {seed}, channel.");
            }
        }
    }

    [Test, Description("Land beside deep water stands no higher than Ground, even where a river ends or turns, so a bank with no shallows is still no cliff.")]
    public void LandBesideDeepWaterIsLow()
    {
        CampaignNeighbourhood neighbourhood = Map()
            .River(2, 2, RiverEdgeSide.East, RiverWidth.Large)
            .River(2, 2, RiverEdgeSide.South, RiverWidth.Large)
            .Build(2, 2);
        int landBesideDeepWater = 0;

        foreach (long seed in Seeds)
        {
            LandscapeRivers rivers = new(seed, inner, neighbourhood);

            (int X, int Y)[] banks = [.. RiverCells(rivers).Where(cell => cell.Value == -2).SelectMany(cell => Adjacent(cell.Key)).Where(cell => rivers.GetDepth(cell.X, cell.Y) is null)];

            Assert.That(banks.Select(cell => rivers.GetBankLimit(cell.X, cell.Y)), Is.All.EqualTo(0), $"Seed {seed}.");
            landBesideDeepWater += banks.Length;
        }

        Assert.That(landBesideDeepWater, Is.GreaterThan(0));
    }

    [Test, Description("Where a Large river carries on as a Medium one, the two join at the tile corner and each keeps its own depth.")]
    public void LargeRiverJoinsMedium()
    {
        CampaignNeighbourhood neighbourhood = Map()
            .River(2, 1, RiverEdgeSide.East, RiverWidth.Medium)
            .River(2, 2, RiverEdgeSide.East, RiverWidth.Large)
            .Build(2, 2);

        foreach (long seed in Seeds)
        {
            LandscapeRivers rivers = new(seed, inner, neighbourhood);
            int column = 3 * inner;
            int row = 2 * inner;

            Assert.That(rivers.GetDepth(column - 1, row), Is.EqualTo(-2));
            Assert.That(rivers.GetDepth(column, row), Is.EqualTo(-2));
            Assert.That(rivers.GetDepth(column - 1, row - 1), Is.EqualTo(-1));
            Assert.That(rivers.GetDepth(column, row - 1), Is.EqualTo(-1));
            Assert.That(IsUnbroken(RiverCells(rivers).Keys), Is.True, $"Seed {seed}.");
        }
    }

    [Test, Description("Land may rise one level per tile away from a river, so hills slope down to the bank instead of dropping into it.")]
    public void BankLimitRisesOnePerTile()
    {
        CampaignNeighbourhood neighbourhood = Map().River(2, 2, RiverEdgeSide.East, RiverWidth.Medium).Build(2, 2);
        LandscapeRivers rivers = new(seed: 1, inner, neighbourhood);

        // The first row of an edge is always two wide, so the bank starts at a known column.
        int row = 2 * inner;
        int bank = 3 * inner;

        Assert.That(Enumerable.Range(1, 5).Select(distance => rivers.GetBankLimit(bank + distance, row)), Is.EqualTo(new int?[] { 1, 2, 3, 4, null }));
    }

    [Test, Description("The maps either side of a river draw the same river, because both work it out from the edge and not from themselves.")]
    public void BothSidesOfAnEdgeDescribeTheSameRiver()
    {
        NeighbourhoodBuilder map = Map()
            .River(2, 2, RiverEdgeSide.East, RiverWidth.Large)
            .River(2, 1, RiverEdgeSide.South, RiverWidth.Medium)
            .River(3, 2, RiverEdgeSide.South, RiverWidth.Medium);

        foreach (long seed in Seeds)
        {
            LandscapeRivers west = new(seed, inner, map.Build(2, 2));
            LandscapeRivers east = new(seed, inner, map.Build(3, 2));

            for (int y = (2 * inner) - 2; y < (3 * inner) + 2; y++)
            {
                for (int x = (3 * inner) - 6; x < (3 * inner) + 6; x++)
                {
                    Assert.That(west.GetDepth(x, y), Is.EqualTo(east.GetDepth(x, y)), $"Seed {seed}, cell ({x}, {y}).");
                    Assert.That(west.GetBankLimit(x, y), Is.EqualTo(east.GetBankLimit(x, y)), $"Seed {seed}, cell ({x}, {y}).");
                }
            }
        }
    }
}
