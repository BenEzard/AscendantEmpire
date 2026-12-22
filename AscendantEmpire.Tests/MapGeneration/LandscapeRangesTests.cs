using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for which high campaign tiles are joined by a range, and for the ridges that join them.
/// </summary>
[TestFixture]
internal class LandscapeRangesTests
{
    private const int _INNER = 47;
    private const int _SEED_COUNT = 200;

    private static IEnumerable<long> Seeds => Enumerable.Range(1, _SEED_COUNT).Select(seed => (long)seed);

    private static LandscapeRanges Ranges(long seed, NeighbourhoodBuilder map, int centreX, int centreY)
    {
        return new LandscapeRanges(seed, _INNER, map.Build(centreX, centreY));
    }

    private static NeighbourhoodBuilder RandomMap(int size, bool wraps, Random random)
    {
        CampaignMapGeographyType[] choices = [CampaignMapGeographyType.Hilly, CampaignMapGeographyType.Hilly, CampaignMapGeographyType.Mountainous, CampaignMapGeographyType.Flat];
        NeighbourhoodBuilder map = new(size, size, wraps);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                map.Set(x, y, BiomeType.Grassland, choices[random.Next(choices.Length)]);
            }
        }

        return map;
    }

    [Test, Description("Each end of a join works it out from its own neighbours, so both must get the same ridge or neighbouring maps would not meet.")]
    public void BothEndsAgreeOnAJoin([Values] bool wraps)
    {
        const int size = 6;
        Random random = new(1);
        int joins = 0;

        foreach (long seed in Seeds.Take(40))
        {
            NeighbourhoodBuilder map = RandomMap(size, wraps, random);

            for (int index = 0; index < size * size; index++)
            {
                int x = index % size;
                int y = index / size;

                foreach (LandscapeRanges.Ridge ridge in Ranges(seed, map, x, y).GetRidges(x, y).Where(ridge => !ridge.IsLone))
                {
                    // One end of the ridge is in this tile, at (0, 0), and the other is in the tile a step away.
                    int stepX = (int)Math.Floor(ridge.Start.X) + (int)Math.Floor(ridge.End.X);
                    int stepY = (int)Math.Floor(ridge.Start.Y) + (int)Math.Floor(ridge.End.Y);
                    int otherX = LandscapeMath.Modulo(x + stepX, size);
                    int otherY = LandscapeMath.Modulo(y + stepY, size);

                    IReadOnlyList<LandscapeRanges.Ridge> others = Ranges(seed, map, otherX, otherY).GetRidges(otherX, otherY);

                    Assert.That(others.Count(other => IsSame(ridge, other, stepX, stepY)), Is.EqualTo(1), $"Seed {seed}, tile ({x}, {y}), step ({stepX}, {stepY}).");
                    joins++;
                }
            }
        }

        Assert.That(joins, Is.GreaterThan(100));
    }

    private static bool IsSame(LandscapeRanges.Ridge ridge, LandscapeRanges.Ridge other, int stepX, int stepY)
    {
        return IsSameEnd(ridge.Start, other.Start, stepX, stepY)
            && IsSameEnd(ridge.End, other.End, stepX, stepY)
            && ridge.Passes.SequenceEqual(other.Passes)
            && ridge.IsCorner == other.IsCorner
            && ridge.IsSteepOnRight == other.IsSteepOnRight;
    }

    private static bool IsSameEnd(LandscapeRanges.RidgeEnd end, LandscapeRanges.RidgeEnd other, int stepX, int stepY)
    {
        return Math.Abs(end.X - stepX - other.X) < 1e-9
            && Math.Abs(end.Y - stepY - other.Y) < 1e-9
            && end.Height == other.Height
            && end.HalfWidth == other.HalfWidth;
    }

    [TestCase(1, 0, Description = "Hilly tiles in a row nearly always carry a range.")]
    [TestCase(0, 1, Description = "Hilly tiles in a column nearly always carry a range.")]
    [TestCase(1, 1, Description = "Hilly tiles running south-east nearly always carry a range, though they only meet at corners.")]
    [TestCase(1, -1, Description = "Hilly tiles running north-east nearly always carry a range, though they only meet at corners.")]
    public void ALineCarriesARange(int stepX, int stepY)
    {
        NeighbourhoodBuilder map = new(width: 5, height: 5, wraps: false);

        for (int along = -2; along <= 2; along++)
        {
            map.Set(2 + (along * stepX), 2 + (along * stepY), BiomeType.Grassland, CampaignMapGeographyType.Hilly);
        }

        Assert.That(Seeds.Count(seed => Ranges(seed, map, 2, 2).GetRidges(2, 2).Count > 0), Is.AtLeast(_SEED_COUNT * 0.95));
    }

    [TestCase(2, 2, Description = "A Hilly tile on its own is usually rounded hills, with a short ridge now and then for variety.")]
    [TestCase(0, 0, Description = "Terrain repeats beyond the edge of the map, but a Hilly tile there is still on its own.")]
    public void ALoneTileIsMostlyRounded(int x, int y)
    {
        NeighbourhoodBuilder map = new NeighbourhoodBuilder(width: 5, height: 5, wraps: false).Set(x, y, BiomeType.Grassland, CampaignMapGeographyType.Hilly);
        LandscapeRanges.Ridge[] ridges = [.. Seeds.SelectMany(seed => Ranges(seed, map, x, y).GetRidges(x, y))];

        Assert.That(ridges, Has.Length.InRange(_SEED_COUNT * 0.1, _SEED_COUNT * 0.3));
        Assert.That(ridges.Select(ridge => ridge.IsLone), Is.All.True);
    }

    [Test, Description("A large block of hills is a mix, so that Hilly country does not all look the same.")]
    public void AboutHalfOfABlockCarriesARange()
    {
        NeighbourhoodBuilder map = new NeighbourhoodBuilder(width: 12, height: 12, wraps: false).Fill(BiomeType.Grassland, CampaignMapGeographyType.Hilly);
        int[] middle = [.. Enumerable.Range(2, 8)];

        double share = Seeds.SelectMany(seed => middle.SelectMany(y => middle.Select(x => Ranges(seed, map, x, y).GetRidges(x, y).Count > 0 ? 1.0 : 0.0))).Average();

        Assert.That(share, Is.InRange(0.4, 0.55));
    }

    [Test, Description("Nothing lies beyond the edge of a map that does not wrap, so no range runs off it.")]
    public void NoRidgeRunsOffTheMap()
    {
        NeighbourhoodBuilder map = new NeighbourhoodBuilder(width: 5, height: 5, wraps: false).Fill(BiomeType.Grassland, CampaignMapGeographyType.Hilly);
        LandscapeRanges.Ridge[] ridges = [.. Seeds.SelectMany(seed => Ranges(seed, map, 0, 0).GetRidges(0, 0))];

        Assert.That(ridges, Is.Not.Empty);
        Assert.That(ridges.SelectMany(ridge => new[] { ridge.Start.X, ridge.Start.Y, ridge.End.X, ridge.End.Y }), Is.All.GreaterThan(0));
    }

    [Test, Description("The tiles that shape a point change halfway across a tile, and a ridge that only one side knew about would leave a step there.")]
    public void NothingStepsHalfwayAcrossATile([Values] bool isDownwards)
    {
        const double nudge = 1e-9;
        NeighbourhoodBuilder map = new NeighbourhoodBuilder(width: 5, height: 5, wraps: false).Fill(BiomeType.Grassland, CampaignMapGeographyType.Hilly);

        foreach (long seed in Seeds)
        {
            LandscapeRanges ranges = Ranges(seed, map, 2, 2);

            for (int step = 0; step < 50; step++)
            {
                double along = (step + 0.5) / 50;
                LandscapeRanges.RangeEffect before = ranges.GetEffect(At(0.5 - nudge, along));
                LandscapeRanges.RangeEffect after = ranges.GetEffect(At(0.5 + nudge, along));

                Assert.That(after.Height, Is.EqualTo(before.Height).Within(1e-3), $"Seed {seed}, {along} along.");
                Assert.That(after.PassStrength, Is.EqualTo(before.PassStrength).Within(1e-3), $"Seed {seed}, {along} along.");
            }
        }

        LandscapePosition At(double across, double along)
        {
            return new LandscapePosition(TileX: 2, TileY: 2, FractionX: isDownwards ? along : across, FractionY: isDownwards ? across : along);
        }
    }
}
