using AscendantEmpire.Application.MapGeneration;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.Domain.Enums.Maps;

using static AscendantEmpire.Application.MapGeneration.BattleMapGenerator;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for the terrain of a Battle Map: that neighbouring maps meet exactly, and that each kind of campaign tile looks like itself.
/// </summary>
/// <remarks>
/// The shares of each height are measured over many seeds, because any single map is free to be flatter or hillier than most.
/// </remarks>
[TestFixture(18)]
[TestFixture(51)]
internal class BattleMapGeneratorTests(int size)
{
    private const int _SEED_COUNT = 40;
    private const int _OVERLAP = BORDER_WIDTH * 2;

    private static readonly (BiomeType Biome, CampaignMapGeographyType Geography)[] _TERRAINS =
    [
        (BiomeType.Grassland, CampaignMapGeographyType.Flat),
        (BiomeType.Forest, CampaignMapGeographyType.Hilly),
        (BiomeType.Coastal, CampaignMapGeographyType.ShallowWater),
        (BiomeType.Ocean, CampaignMapGeographyType.DeepWater)
    ];

    private static IEnumerable<long> Seeds => Enumerable.Range(1, _SEED_COUNT).Select(seed => (long)seed);

    private static NeighbourhoodBuilder Map()
    {
        return new NeighbourhoodBuilder(width: 5, height: 5, wraps: false);
    }

    private BattleMapData Generate(long seed, CampaignNeighbourhood neighbourhood)
    {
        return BattleMapGenerator.Generate(seed, size, neighbourhood);
    }

    private BattleMapAltitude[] GenerateAltitudes(CampaignNeighbourhood neighbourhood)
    {
        return [.. Seeds.SelectMany(seed => Generate(seed, neighbourhood).Altitudes)];
    }

    private (BattleMapAltitude, BiomeType, BattleMapBiomeType)[] Columns(BattleMapData map, int first)
    {
        return [.. Enumerable.Range(0, size).SelectMany(y => Enumerable.Range(first, _OVERLAP).Select(x => Tile(map, (y * size) + x)))];
    }

    private (BattleMapAltitude, BiomeType, BattleMapBiomeType)[] Rows(BattleMapData map, int first)
    {
        return [.. Enumerable.Range(first, _OVERLAP).SelectMany(y => Enumerable.Range(0, size).Select(x => Tile(map, (y * size) + x)))];
    }

    private static (BattleMapAltitude, BiomeType, BattleMapBiomeType) Tile(BattleMapData map, int index)
    {
        return (map.Altitudes[index], map.Biomes[index], map.BattleMapBiomes[index]);
    }

    /// <summary>The height difference between every pair of tiles that share an edge.</summary>
    private IEnumerable<int> Steps(BattleMapAltitude[] altitudes)
    {
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int altitude = (int)altitudes[(y * size) + x];

                if (x + 1 < size)
                {
                    yield return Math.Abs(altitude - (int)altitudes[(y * size) + x + 1]);
                }

                if (y + 1 < size)
                {
                    yield return Math.Abs(altitude - (int)altitudes[((y + 1) * size) + x]);
                }
            }
        }
    }

    private static double Share(IReadOnlyCollection<BattleMapAltitude> altitudes, BattleMapAltitude altitude)
    {
        return altitudes.Count(value => value == altitude) / (double)altitudes.Count;
    }

    [Test, Description("The land two neighbouring maps both show is identical in each, whatever the terrain and rivers, so the world reads as one place.")]
    public void NeighbouringMapsShareTheirOverlap([Values] RiverWidth river)
    {
        foreach ((BiomeType Biome, CampaignMapGeographyType Geography) here in _TERRAINS)
        {
            foreach ((BiomeType Biome, CampaignMapGeographyType Geography) there in _TERRAINS)
            {
                NeighbourhoodBuilder map = Map()
                    .Fill(here.Biome, here.Geography)
                    .Set(3, 2, there.Biome, there.Geography)
                    .Set(2, 3, there.Biome, there.Geography)
                    .River(2, 2, RiverEdgeSide.East, river)
                    .River(2, 2, RiverEdgeSide.South, river);

                for (int seed = 1; seed <= 4; seed++)
                {
                    BattleMapData centre = Generate(seed, map.Build(2, 2));
                    BattleMapData east = Generate(seed, map.Build(3, 2));
                    BattleMapData south = Generate(seed, map.Build(2, 3));

                    Assert.That(Columns(east, 0), Is.EqualTo(Columns(centre, size - _OVERLAP)), $"{here} to {there}, east, seed {seed}.");
                    Assert.That(Rows(south, 0), Is.EqualTo(Rows(centre, size - _OVERLAP)), $"{here} to {there}, south, seed {seed}.");
                }
            }
        }
    }

    [Test, Description("On a wrapping map the last column's maps meet the first column's, since Forces can walk between them.")]
    public void MapsMatchAcrossAWrappedEdge()
    {
        NeighbourhoodBuilder map = new NeighbourhoodBuilder(width: 5, height: 5, wraps: true)
            .Set(4, 2, BiomeType.Forest, CampaignMapGeographyType.Hilly)
            .River(4, 2, RiverEdgeSide.East, RiverWidth.Medium);

        foreach (long seed in Seeds)
        {
            Assert.That(Columns(Generate(seed, map.Build(0, 2)), 0), Is.EqualTo(Columns(Generate(seed, map.Build(4, 2)), size - _OVERLAP)), $"Seed {seed}.");
        }
    }

    [Test, Description("A wrapping map so small that one tile is both the east and west neighbour still generates, and still meets itself.")]
    public void TinyWrappingMapGenerates()
    {
        NeighbourhoodBuilder map = new NeighbourhoodBuilder(width: 2, height: 1, wraps: true).Set(1, 0, BiomeType.Forest, CampaignMapGeographyType.Hilly);

        BattleMapData first = Generate(1, map.Build(0, 0));
        BattleMapData second = Generate(1, map.Build(1, 0));

        Assert.That(Columns(second, 0), Is.EqualTo(Columns(first, size - _OVERLAP)));
        Assert.That(Columns(first, 0), Is.EqualTo(Columns(second, size - _OVERLAP)));
    }

    [Test, Description("The same seed always gives the same map and another seed a different one, which is what makes a preview worth trusting.")]
    public void SameInputsGiveTheSameMap()
    {
        CampaignNeighbourhood neighbourhood = Map().Fill(BiomeType.Forest, CampaignMapGeographyType.Hilly).Build(2, 2);

        BattleMapAltitude[] altitudes = Generate(1, neighbourhood).Altitudes;

        Assert.That(Generate(1, neighbourhood).Altitudes, Is.EqualTo(altitudes));
        Assert.That(Generate(2, neighbourhood).Altitudes, Is.Not.EqualTo(altitudes));
    }

    [Test, Description("Flat country is mostly level with a few gentle rises, and never has a hill or a cliff.")]
    public void FlatIsMostlyFlat()
    {
        CampaignNeighbourhood neighbourhood = Map().Build(2, 2);
        BattleMapAltitude[] altitudes = GenerateAltitudes(neighbourhood);

        Assert.That(Share(altitudes, BattleMapAltitude.Ground), Is.InRange(0.75, 0.97));
        Assert.That(altitudes, Is.All.InRange(BattleMapAltitude.Ground, BattleMapAltitude.Medium));
        Assert.That(Seeds.SelectMany(seed => Steps(Generate(seed, neighbourhood).Altitudes)), Is.All.LessThan(3));
    }

    [Test, Description("Hilly country uses every height above water, favours none of them too heavily, and has the occasional cliff.")]
    public void HillyIsVaried()
    {
        CampaignNeighbourhood neighbourhood = Map().Fill(BiomeType.Grassland, CampaignMapGeographyType.Hilly).Build(2, 2);
        BattleMapAltitude[] altitudes = GenerateAltitudes(neighbourhood);
        int[] steps = [.. Seeds.SelectMany(seed => Steps(Generate(seed, neighbourhood).Altitudes))];

        for (BattleMapAltitude altitude = BattleMapAltitude.Ground; altitude <= BattleMapAltitude.Peak; altitude++)
        {
            Assert.That(Share(altitudes, altitude), Is.GreaterThan(0).And.AtMost(0.5), $"{altitude}.");
        }

        Assert.That(steps.Count(step => step >= 3) / (double)steps.Length, Is.GreaterThan(0).And.AtMost(0.03));
    }

    [Test, Description("Mountains have no ranges yet, so they are mostly high ground with broad peaks and no foothills.")]
    public void MountainousKeepsItsShape()
    {
        BattleMapAltitude[] altitudes = GenerateAltitudes(Map().Fill(BiomeType.Grassland, CampaignMapGeographyType.Mountainous).Build(2, 2));

        Assert.That(Share(altitudes, BattleMapAltitude.Medium), Is.InRange(0.4, 0.5));
        Assert.That(Share(altitudes, BattleMapAltitude.Peak), Is.InRange(0.07, 0.15));
    }

    [Test, Description("A range runs up to a Mountainous tile but never changes its ground, whatever stands around it.")]
    public void MountainousGroundIgnoresRanges()
    {
        CampaignNeighbourhood amongHills = Map().Fill(BiomeType.Grassland, CampaignMapGeographyType.Hilly).Set(2, 2, BiomeType.Grassland, CampaignMapGeographyType.Mountainous).Build(2, 2);
        CampaignNeighbourhood amongMountains = Map().Fill(BiomeType.Grassland, CampaignMapGeographyType.Mountainous).Build(2, 2);

        foreach (long seed in Seeds)
        {
            Assert.That(Inside(Generate(seed, amongHills).Altitudes), Is.EqualTo(Inside(Generate(seed, amongMountains).Altitudes)), $"Seed {seed}.");
        }
    }

    /// <summary>The part of a map inside its border.</summary>
    private BattleMapAltitude[] Inside(BattleMapAltitude[] altitudes)
    {
        return [.. altitudes.Where((_, index) => Math.Min(index % size, index / size) >= BORDER_WIDTH && Math.Max(index % size, index / size) < size - BORDER_WIDTH)];
    }

    private static NeighbourhoodBuilder LineOfHills()
    {
        NeighbourhoodBuilder map = Map();

        for (int x = 0; x < 5; x++)
        {
            map.Set(x, 2, BiomeType.Grassland, CampaignMapGeographyType.Hilly);
        }

        return map;
    }

    [Test, Description("A range stands above low foothills, which is what makes it read as a line instead of one more hill among many.")]
    public void ALineStandsAboveItsFoothills()
    {
        BattleMapAltitude[] altitudes = GenerateAltitudes(LineOfHills().Build(2, 2));

        Assert.That(Share(altitudes, BattleMapAltitude.Ground), Is.GreaterThan(0.1));
        Assert.That(altitudes.Count(altitude => altitude >= BattleMapAltitude.VeryHigh) / (double)altitudes.Length, Is.GreaterThan(0.05));
    }

    [Test, Description("Lowering the ground beside a range adds no water, and raising the range never dams a river.")]
    public void RangesAddNoStrayWater()
    {
        CampaignNeighbourhood neighbourhood = LineOfHills().River(2, 2, RiverEdgeSide.East, RiverWidth.Large).Build(2, 2);
        int inner = size - _OVERLAP;
        int firstCell = (2 * inner) - BORDER_WIDTH;

        foreach (long seed in Seeds)
        {
            BattleMapAltitude[] altitudes = Generate(seed, neighbourhood).Altitudes;
            LandscapeRivers rivers = new(seed, inner, neighbourhood);
            bool[] isRiver = [.. Enumerable.Range(0, altitudes.Length).Select(index => rivers.GetDepth(firstCell + (index % size), firstCell + (index / size)) is not null)];

            Assert.That(altitudes.Select(altitude => altitude < BattleMapAltitude.Ground), Is.EqualTo(isRiver), $"Seed {seed}.");
        }
    }

    [Test, Description("Whatever mix of country a map holds, every tile it shares with a neighbour is the same in both, diagonals and wrapped edges included.")]
    public void RandomCountryMeetsItsNeighbours([Values] bool wraps)
    {
        const int mapSize = 5;
        CampaignMapGeographyType[] choices =
        [
            CampaignMapGeographyType.Hilly, CampaignMapGeographyType.Hilly, CampaignMapGeographyType.Hilly,
            CampaignMapGeographyType.Mountainous, CampaignMapGeographyType.Flat, CampaignMapGeographyType.ShallowWater
        ];
        Random random = new(1);
        int inner = size - _OVERLAP;

        for (int seed = 1; seed <= 6; seed++)
        {
            NeighbourhoodBuilder map = new(mapSize, mapSize, wraps);

            for (int index = 0; index < mapSize * mapSize; index++)
            {
                CampaignMapGeographyType geography = choices[random.Next(choices.Length)];
                map.Set(index % mapSize, index / mapSize, geography == CampaignMapGeographyType.ShallowWater ? BiomeType.Coastal : BiomeType.Grassland, geography);
            }

            for (int y = 0; y < mapSize; y++)
            {
                map.River(2, y, RiverEdgeSide.East, RiverWidth.Large);
            }

            BattleMapAltitude[][] maps = [.. Enumerable.Range(0, mapSize * mapSize).Select(index => Generate(seed, map.Build(index % mapSize, index / mapSize)).Altitudes)];

            for (int index = 0; index < maps.Length; index++)
            {
                foreach ((int stepX, int stepY) in new[] { (1, 0), (0, 1), (1, 1), (-1, 1) })
                {
                    int nextX = (index % mapSize) + stepX;
                    int nextY = (index / mapSize) + stepY;

                    if (!wraps && (nextX < 0 || nextX >= mapSize || nextY >= mapSize))
                    {
                        continue;
                    }

                    BattleMapAltitude[] there = maps[(LandscapeMath.Modulo(nextY, mapSize) * mapSize) + LandscapeMath.Modulo(nextX, mapSize)];

                    Assert.That(Window(there, -stepX * inner, -stepY * inner), Is.EqualTo(Window(maps[index], stepX * inner, stepY * inner)), $"Seed {seed}, tile {index}, step ({stepX}, {stepY}).");
                }
            }
        }
    }

    /// <summary>The part of a map that would still be on it if it were moved by an offset.</summary>
    private BattleMapAltitude[] Window(BattleMapAltitude[] altitudes, int offsetX, int offsetY)
    {
        return [.. altitudes.Where((_, index) => (index % size) - offsetX >= 0 && (index % size) - offsetX < size && (index / size) - offsetY >= 0 && (index / size) - offsetY < size)];
    }

    [Test, Description("Every pass lets a Unit through to the far side of the range without climbing a cliff, or a range would be a wall.")]
    public void EveryPassCanBeCrossed()
    {
        const int seedCount = 200;
        NeighbourhoodBuilder map = LineOfHills();
        int inner = size - _OVERLAP;
        int passCount = 0;

        for (int seed = 1; seed <= seedCount; seed++)
        {
            LandscapeTerrain[] terrains = [new(seed, inner, map.Build(2, 2)), new(seed, inner, map.Build(3, 2))];

            foreach (LandscapeRanges.Ridge ridge in new LandscapeRanges(seed, inner, map.Build(2, 2)).GetRidges(2, 2).Where(ridge => ridge.End.X > 1))
            {
                foreach (double pass in ridge.Passes)
                {
                    Assert.That(IsOpen(ridge, pass, terrains), Is.True, $"Seed {seed}, pass at {pass}.");
                    passCount++;
                }
            }
        }

        Assert.That(passCount, Is.GreaterThan(seedCount / 2));
    }

    [Test, Description("The ridge dips at its passes, so they can be seen on the map as the way through.")]
    public void PassesAreLowerThanTheRidge()
    {
        NeighbourhoodBuilder map = LineOfHills();
        int inner = size - _OVERLAP;
        List<int> atPasses = [];
        List<int> elsewhere = [];

        for (int seed = 1; seed <= 200; seed++)
        {
            LandscapeTerrain[] terrains = [new(seed, inner, map.Build(2, 2)), new(seed, inner, map.Build(3, 2))];

            foreach (LandscapeRanges.Ridge ridge in new LandscapeRanges(seed, inner, map.Build(2, 2)).GetRidges(2, 2).Where(ridge => ridge.End.X > 1 && ridge.Passes.Count == 1))
            {
                double pass = ridge.Passes[0];

                atPasses.Add(AltitudeAlong(ridge, pass, terrains));
                elsewhere.Add(AltitudeAlong(ridge, pass < 0.5 ? pass + 0.25 : pass - 0.25, terrains));
            }
        }

        Assert.That(elsewhere.Average() - atPasses.Average(), Is.GreaterThan(1));

        int AltitudeAlong(LandscapeRanges.Ridge ridge, double along, LandscapeTerrain[] terrains)
        {
            int x = (int)((ridge.Start.X + (along * (ridge.End.X - ridge.Start.X))) * inner);
            int y = (int)((ridge.Start.Y + (along * (ridge.End.Y - ridge.Start.Y))) * inner);

            return terrains[x / inner].GetAltitude((2 * inner) + x, (2 * inner) + y);
        }
    }

    /// <summary>
    /// Whether the ground at a pass can be walked from one side of its ridge to the other. The ridge starts on tile (2, 2) and ends on tile (3, 2).
    /// </summary>
    private bool IsOpen(LandscapeRanges.Ridge ridge, double pass, LandscapeTerrain[] terrains)
    {
        const double halfCorridor = 0.15;
        const double furthestAcross = 0.36;
        const double isPastTheFoot = 0.28;

        int inner = size - _OVERLAP;
        double lengthX = ridge.End.X - ridge.Start.X;
        double lengthY = ridge.End.Y - ridge.Start.Y;
        double length = Math.Sqrt((lengthX * lengthX) + (lengthY * lengthY));
        Dictionary<(int X, int Y), (int Altitude, double Across)> corridor = [];

        for (int y = -inner; y < inner * 2; y++)
        {
            for (int x = 0; x < inner * 2; x++)
            {
                double fromStartX = ((x + 0.5) / inner) - ridge.Start.X;
                double fromStartY = ((y + 0.5) / inner) - ridge.Start.Y;
                double along = ((fromStartX * lengthX) + (fromStartY * lengthY)) / length;
                double across = ((fromStartY * lengthX) - (fromStartX * lengthY)) / length;

                if (Math.Abs(along - (pass * length)) < halfCorridor && Math.Abs(across) < furthestAcross)
                {
                    corridor[(x, y)] = (terrains[x / inner].GetAltitude((2 * inner) + x, (2 * inner) + y), across);
                }
            }
        }

        HashSet<(int X, int Y)> reached = [.. corridor.Where(cell => cell.Value.Across < -isPastTheFoot).Select(cell => cell.Key)];
        Queue<(int X, int Y)> queue = new(reached);

        while (queue.TryDequeue(out (int X, int Y) cell))
        {
            foreach ((int X, int Y) next in new[] { (cell.X - 1, cell.Y), (cell.X + 1, cell.Y), (cell.X, cell.Y - 1), (cell.X, cell.Y + 1) })
            {
                if (corridor.TryGetValue(next, out (int Altitude, double Across) there) && Math.Abs(there.Altitude - corridor[cell].Altitude) < 3 && reached.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return reached.Any(cell => corridor[cell].Across > isPastTheFoot);
    }

    [Test, Description("Every tile's ground cover is its biome's plain row, a river, a stream's, or a sub-biome whose rule allows that biome, altitude and setting, so no Mangrove sits up a hill.")]
    public void GroundCoverFollowsItsRules()
    {
        NeighbourhoodBuilder map = Map()
            .Fill(BiomeType.Jungle, CampaignMapGeographyType.Hilly)
            .Set(2, 2, BiomeType.Grassland, CampaignMapGeographyType.Flat)
            .Set(3, 2, BiomeType.Coastal, CampaignMapGeographyType.ShallowWater)
            .Set(1, 2, BiomeType.Ice, CampaignMapGeographyType.Mountainous)
            .Set(2, 3, BiomeType.Desert, CampaignMapGeographyType.Flat)
            .River(2, 2, RiverEdgeSide.South, RiverWidth.Large);

        int inner = size - _OVERLAP;
        int firstCell = (2 * inner) - BORDER_WIDTH;

        foreach (long seed in Seeds)
        {
            CampaignNeighbourhood neighbourhood = map.Build(2, 2);
            BattleMapData data = Generate(seed, neighbourhood);
            Dictionary<(int X, int Y), BattleMapBiomeType> streams = LandscapeStreams.Find(seed, inner, neighbourhood, new LandscapeTerrain(seed, inner, neighbourhood), firstCell, firstCell, size);

            for (int index = 0; index < data.BattleMapBiomes.Length; index++)
            {
                BattleMapBiomeType cover = data.BattleMapBiomes[index];
                int altitude = (int)data.Altitudes[index];

                if (cover == LandscapeSubBiomes.GetPlain(data.Biomes[index]))
                {
                    continue;
                }

                // A stream and the lake or swamp at its end lie wherever the land takes them, so they are checked by the stream tests instead.
                if (streams.TryGetValue((firstCell + (index % size), firstCell + (index / size)), out BattleMapBiomeType stream))
                {
                    Assert.That(cover, Is.EqualTo(stream), $"Seed {seed}, tile {index}.");
                    Assert.That(altitude, Is.AtLeast(0), $"Seed {seed}, tile {index}: a stream runs over land.");
                    continue;
                }

                if (cover == BattleMapBiomeType.MajorRiver)
                {
                    Assert.That(data.Altitudes[index], Is.EqualTo(BattleMapAltitude.DeepWater), $"Seed {seed}, tile {index}: a Major river is deep from bank to bank.");
                    continue;
                }

                Assert.That(
                    LandscapeSubBiomes.RULES.Any(rule => rule.Biome == cover && rule.Under.Contains(data.Biomes[index]) && altitude >= rule.Lowest && altitude <= rule.Highest),
                    Is.True,
                    $"Seed {seed}, tile {index}: {cover} on {data.Biomes[index]} at altitude {altitude}.");
            }
        }
    }

    [TestCase(BiomeType.Grassland, CampaignMapGeographyType.Flat, Description = "Open grassland keeps most of its plain ground while still gaining some sub-biomes.")]
    [TestCase(BiomeType.Forest, CampaignMapGeographyType.Hilly, Description = "Hilly forest keeps most of its plain ground while still gaining some sub-biomes.")]
    [TestCase(BiomeType.Desert, CampaignMapGeographyType.Flat, Description = "Desert keeps most of its plain ground while still gaining some sub-biomes.")]
    public void SubBiomesCoverAboutAQuarterAtMost(BiomeType biome, CampaignMapGeographyType geography)
    {
        CampaignNeighbourhood neighbourhood = Map().Fill(biome, geography).Build(2, 2);
        BattleMapBiomeType[] covers = [.. Seeds.SelectMany(seed => Generate(seed, neighbourhood).BattleMapBiomes)];

        double share = covers.Count(cover => cover != LandscapeSubBiomes.GetPlain(biome)) / (double)covers.Length;

        Assert.That(share, Is.InRange(0.03, 0.27));
    }

    [Test, Description("Fords are rare and only ever lie on a river, so most river maps have none and a map with no river never does.")]
    public void FordsAreRareAndOnlyOnRivers()
    {
        NeighbourhoodBuilder river = Map().Fill(BiomeType.Grassland, CampaignMapGeographyType.Flat).River(2, 2, RiverEdgeSide.East, RiverWidth.Medium);
        NeighbourhoodBuilder dry = Map().Fill(BiomeType.Grassland, CampaignMapGeographyType.Flat);
        long[] seeds = [.. Enumerable.Range(1, 200).Select(seed => (long)seed)];

        int riverMapsWithFords = seeds.Count(seed => Generate(seed, river.Build(2, 2)).BattleMapBiomes.Contains(BattleMapBiomeType.Ford));

        Assert.That(riverMapsWithFords, Is.InRange(10, 45));
        Assert.That(seeds.Take(_SEED_COUNT).Any(seed => Generate(seed, dry.Build(2, 2)).BattleMapBiomes.Contains(BattleMapBiomeType.Ford)), Is.False);
    }

    [Test, Description("A ford is shallow and on a Medium river's own tiles, whatever river it meets and whatever lies on the far bank, so it can always be waded.")]
    public void FordsAreShallowAndOnMediumRivers(
        [Values] RiverWidth meeting,
        [Values(CampaignMapGeographyType.Flat, CampaignMapGeographyType.ShallowWater, CampaignMapGeographyType.DeepWater)] CampaignMapGeographyType farBank)
    {
        CampaignNeighbourhood neighbourhood = Map()
            .Set(3, 2, farBank == CampaignMapGeographyType.Flat ? BiomeType.Grassland : BiomeType.Ocean, farBank)
            .River(2, 2, RiverEdgeSide.East, RiverWidth.Medium)
            .River(2, 2, RiverEdgeSide.South, meeting)
            .Build(2, 2);
        int inner = size - _OVERLAP;
        int firstCell = (2 * inner) - BORDER_WIDTH;
        List<(RiverWidth River, BattleMapAltitude Altitude)> fords = [];

        for (long seed = 1; seed <= 100; seed++)
        {
            BattleMapData data = Generate(seed, neighbourhood);
            LandscapeRivers rivers = new(seed, inner, neighbourhood);

            fords.AddRange(Enumerable.Range(0, data.BattleMapBiomes.Length)
                .Where(index => data.BattleMapBiomes[index] == BattleMapBiomeType.Ford)
                .Select(index => (rivers.GetWidth(firstCell + (index % size), firstCell + (index / size)), data.Altitudes[index])));
        }

        Assert.That(fords, Is.Not.Empty);
        Assert.That(fords, Is.All.EqualTo((RiverWidth.Medium, BattleMapAltitude.ShallowWater)));
    }

    [Test, Description("Open ocean is deep water from edge to edge, so one such map is as good as another.")]
    public void OpenOceanIsAllDeep()
    {
        CampaignNeighbourhood neighbourhood = Map().Fill(BiomeType.Ocean, CampaignMapGeographyType.DeepWater).Build(2, 2);

        Assert.That(GenerateAltitudes(neighbourhood), Is.All.EqualTo(BattleMapAltitude.DeepWater));
        Assert.That(Generate(1, neighbourhood).Biomes, Is.All.EqualTo(BiomeType.Ocean));
    }

    [Test, Description("Shallows are mostly shallow with some deeper water, and never break the surface away from land.")]
    public void ShallowsAreMostlyShallow()
    {
        BattleMapAltitude[] altitudes = GenerateAltitudes(Map().Fill(BiomeType.Coastal, CampaignMapGeographyType.ShallowWater).Build(2, 2));

        Assert.That(altitudes, Is.All.InRange(BattleMapAltitude.DeepWater, BattleMapAltitude.ShallowWater));
        Assert.That(Share(altitudes, BattleMapAltitude.ShallowWater), Is.InRange(0.6, 0.99));
    }

    [TestCase(CampaignMapGeographyType.Flat, CampaignMapGeographyType.Hilly, Description = "Flat land among hills has no stray water, since nothing near it is wet.")]
    [TestCase(CampaignMapGeographyType.Hilly, CampaignMapGeographyType.Flat, Description = "Hills among flat land have no stray water, since nothing near them is wet.")]
    public void LandWithNoWaterNearbyStaysDry(CampaignMapGeographyType centre, CampaignMapGeographyType around)
    {
        CampaignNeighbourhood neighbourhood = Map().Fill(BiomeType.Grassland, around).Set(2, 2, BiomeType.Grassland, centre).Build(2, 2);

        Assert.That(GenerateAltitudes(neighbourhood), Is.All.AtLeast(BattleMapAltitude.Ground));
    }

    [Test, Description("Water with no land beside it has no islands, because the campaign map would have shown them.")]
    public void WaterWithNoLandNearbyHasNoIslands()
    {
        CampaignNeighbourhood neighbourhood = Map()
            .Fill(BiomeType.Coastal, CampaignMapGeographyType.ShallowWater)
            .Set(2, 2, BiomeType.Ocean, CampaignMapGeographyType.DeepWater)
            .Build(2, 2);

        Assert.That(GenerateAltitudes(neighbourhood), Is.All.AtMost(BattleMapAltitude.ShallowWater));
    }

    [Test, Description("A tile surrounded by another biome still looks like itself: the neighbours only reach in round the edges.")]
    public void OwnBiomeKeepsTheVastMajority()
    {
        CampaignNeighbourhood neighbourhood = Map()
            .Fill(BiomeType.Forest, CampaignMapGeographyType.Flat)
            .Set(2, 2, BiomeType.Grassland, CampaignMapGeographyType.Flat)
            .Build(2, 2);

        foreach (long seed in Seeds)
        {
            BiomeType[] biomes = Generate(seed, neighbourhood).Biomes;
            int[] innerRange = [.. Enumerable.Range(BORDER_WIDTH, size - _OVERLAP)];
            BiomeType[] innerBiomes = [.. innerRange.SelectMany(y => innerRange.Select(x => biomes[(y * size) + x]))];

            Assert.That(innerBiomes.Count(biome => biome == BiomeType.Grassland) / (double)innerBiomes.Length, Is.AtLeast(0.7), $"Seed {seed}.");
        }
    }

    [Test, Description("A neighbour's biome comes in from the side that neighbour is on, so the battlefield matches the campaign map around it.")]
    public void NeighbourBiomesComeInFromTheirOwnSide()
    {
        NeighbourhoodBuilder map = Map();

        for (int y = 0; y < 5; y++)
        {
            map.Set(1, y, BiomeType.Forest, CampaignMapGeographyType.Flat).Set(3, y, BiomeType.Woodland, CampaignMapGeographyType.Flat);
        }

        CampaignNeighbourhood neighbourhood = map.Build(2, 2);
        List<int> forestColumns = [];
        List<int> woodlandColumns = [];

        foreach (long seed in Seeds)
        {
            BiomeType[] biomes = Generate(seed, neighbourhood).Biomes;

            forestColumns.AddRange(Enumerable.Range(0, biomes.Length).Where(index => biomes[index] == BiomeType.Forest).Select(index => index % size));
            woodlandColumns.AddRange(Enumerable.Range(0, biomes.Length).Where(index => biomes[index] == BiomeType.Woodland).Select(index => index % size));
        }

        // Beyond the border, or the neighbour would only be showing on its own land.
        Assert.That(forestColumns.Max(), Is.GreaterThan(BORDER_WIDTH).And.LessThan(size / 2));
        Assert.That(woodlandColumns.Min(), Is.LessThan(size - 1 - BORDER_WIDTH).And.GreaterThanOrEqualTo(size / 2));
    }

    [Test, Description("The biome of water follows its depth, so rivers and shores are drawn as water whatever the land around them is.")]
    public void WaterBiomeFollowsDepth()
    {
        CampaignNeighbourhood neighbourhood = Map()
            .River(2, 2, RiverEdgeSide.East, RiverWidth.Large)
            .River(2, 2, RiverEdgeSide.South, RiverWidth.Medium)
            .Build(2, 2);
        BattleMapData map = Generate(1, neighbourhood);

        IEnumerable<BiomeType> BiomesAt(BattleMapAltitude altitude)
        {
            return map.Biomes.Where((_, index) => map.Altitudes[index] == altitude);
        }

        Assert.That(BiomesAt(BattleMapAltitude.ShallowWater), Is.Not.Empty.And.All.EqualTo(BiomeType.Coastal));
        Assert.That(BiomesAt(BattleMapAltitude.DeepWater), Is.Not.Empty.And.All.EqualTo(BiomeType.Ocean));
        Assert.That(BiomesAt(BattleMapAltitude.Ground), Is.Not.Empty.And.All.EqualTo(BiomeType.Grassland));
    }

    [TestCase(RiverWidth.Medium, Description = "Hills slope down to a Medium river, so it can be reached and forded.")]
    [TestCase(RiverWidth.Large, Description = "Hills slope down to a Large river, so it never runs in a cliff-sided trench.")]
    public void RiverNeverMakesACliff(RiverWidth river)
    {
        CampaignNeighbourhood neighbourhood = Map().Fill(BiomeType.Grassland, CampaignMapGeographyType.Hilly).River(2, 2, RiverEdgeSide.East, river).Build(2, 2);

        foreach (long seed in Seeds)
        {
            BattleMapAltitude[] altitudes = Generate(seed, neighbourhood).Altitudes;

            for (int index = 0; index < altitudes.Length; index++)
            {
                if (altitudes[index] >= BattleMapAltitude.Ground)
                {
                    continue;
                }

                int x = index % size;
                int[] neighbours = [.. new[] { x > 0 ? index - 1 : -1, x < size - 1 ? index + 1 : -1, index - size, index + size }.Where(next => next >= 0 && next < altitudes.Length)];

                Assert.That(neighbours.Select(next => altitudes[next] - altitudes[index]), Is.All.LessThan(3), $"Seed {seed}, tile {index}.");
            }
        }
    }

    /// <summary>
    /// Land with a river up the east edge of tile (2, 2), ending at a corner where tile (3, 1) is sea and, if asked, tile (2, 1) too.
    /// </summary>
    private static NeighbourhoodBuilder RiverMouth(RiverWidth river, CampaignMapGeographyType land, CampaignMapGeographyType sea, bool isHeadOn)
    {
        NeighbourhoodBuilder map = Map().Fill(BiomeType.Grassland, land).Set(3, 1, BiomeType.Ocean, sea);

        return (isHeadOn ? map.Set(2, 1, BiomeType.Ocean, sea) : map).River(2, 2, RiverEdgeSide.East, river);
    }

    /// <summary>Whether water runs unbroken, edge to edge, from one tile of a map to another.</summary>
    private bool IsJoinedByWater(BattleMapAltitude[] altitudes, int from, int to)
    {
        HashSet<int> reached = [from];
        Queue<int> queue = new([from]);

        while (queue.TryDequeue(out int index))
        {
            int x = index % size;
            int[] neighbours = [x > 0 ? index - 1 : -1, x < size - 1 ? index + 1 : -1, index - size, index + size];

            foreach (int next in neighbours.Where(next => next >= 0 && next < altitudes.Length && altitudes[next] < BattleMapAltitude.Ground && reached.Add(next)))
            {
                queue.Enqueue(next);
            }
        }

        return altitudes[from] < BattleMapAltitude.Ground && reached.Contains(to);
    }

    [Test, Description("A river that ends at a sea tile on the campaign map runs out into that sea, whatever the seed and however little of the corner is water.")]
    public void RiverReachesTheSea(
        [Values(RiverWidth.Medium, RiverWidth.Large)] RiverWidth river,
        [Values(CampaignMapGeographyType.Flat, CampaignMapGeographyType.Hilly)] CampaignMapGeographyType land,
        [Values(CampaignMapGeographyType.ShallowWater, CampaignMapGeographyType.DeepWater)] CampaignMapGeographyType sea,
        [Values] bool isHeadOn)
    {
        NeighbourhoodBuilder map = RiverMouth(river, land, sea, isHeadOn);
        int middle = ((size / 2) * size) + (size / 2);

        // The sea tile's map has the river's last cells in its south-west border.
        int riverEnd = ((size - BORDER_WIDTH) * size) + BORDER_WIDTH;

        foreach (long seed in Seeds)
        {
            Assert.That(IsJoinedByWater(Generate(seed, map.Build(3, 1)).Altitudes, riverEnd, middle), Is.True, $"Seed {seed}.");
        }
    }

    [Test, Description("The river's own Battle Map shows the sea in the corner it runs into, instead of stopping the river at dry land.")]
    public void RiverMouthShowsInTheBorder([Values(RiverWidth.Medium, RiverWidth.Large)] RiverWidth river)
    {
        CampaignNeighbourhood neighbourhood = RiverMouth(river, CampaignMapGeographyType.Flat, CampaignMapGeographyType.ShallowWater, isHeadOn: false).Build(2, 2);

        foreach (long seed in Seeds)
        {
            BattleMapAltitude[] altitudes = Generate(seed, neighbourhood).Altitudes;

            Assert.That(new[] { altitudes[size - 2], altitudes[size - 1], altitudes[(2 * size) - 2], altitudes[(2 * size) - 1] }, Is.All.LessThan(BattleMapAltitude.Ground), $"Seed {seed}.");
        }
    }

    [Test, Description("Every river tile is a ford or its own river, even out through the sea, and nothing else is, so movement can tell a river from the sea.")]
    public void RiverTilesAreSavedAsTheirRiver(
        [Values(RiverWidth.Medium, RiverWidth.Large)] RiverWidth river,
        [Values(CampaignMapGeographyType.ShallowWater, CampaignMapGeographyType.DeepWater)] CampaignMapGeographyType sea,
        [Values] bool isHeadOn)
    {
        NeighbourhoodBuilder map = RiverMouth(river, CampaignMapGeographyType.Flat, sea, isHeadOn);
        BattleMapBiomeType ownCover = river == RiverWidth.Large ? BattleMapBiomeType.MajorRiver : BattleMapBiomeType.MediumRiver;
        BattleMapBiomeType[] riverCovers = [BattleMapBiomeType.Ford, BattleMapBiomeType.MediumRiver, BattleMapBiomeType.MajorRiver];
        int inner = size - _OVERLAP;

        foreach ((int tileX, int tileY) in new[] { (2, 2), (3, 1) })
        {
            CampaignNeighbourhood neighbourhood = map.Build(tileX, tileY);
            int firstCellX = (tileX * inner) - BORDER_WIDTH;
            int firstCellY = (tileY * inner) - BORDER_WIDTH;

            foreach (long seed in Seeds)
            {
                BattleMapBiomeType[] covers = Generate(seed, neighbourhood).BattleMapBiomes;
                LandscapeRivers rivers = new(seed, inner, neighbourhood);

                int[] wrong = [.. Enumerable.Range(0, covers.Length).Where(index =>
                {
                    bool isRiver = rivers.GetDepth(firstCellX + (index % size), firstCellY + (index / size)) is not null;

                    return isRiver ? covers[index] != BattleMapBiomeType.Ford && covers[index] != ownCover : riverCovers.Contains(covers[index]);
                })];

                Assert.That(wrong, Is.Empty, $"Seed {seed}, map ({tileX}, {tileY}).");
                Assert.That(covers, Does.Contain(ownCover), $"Seed {seed}, map ({tileX}, {tileY}).");
            }
        }
    }

    [Test, Description("The maps around a river mouth agree about it, and it never cuts a cliff into the hills beside it.")]
    public void RiverMouthMatchesItsNeighboursAndMakesNoCliff([Values(RiverWidth.Medium, RiverWidth.Large)] RiverWidth river, [Values] bool isHeadOn)
    {
        NeighbourhoodBuilder map = RiverMouth(river, CampaignMapGeographyType.Hilly, CampaignMapGeographyType.ShallowWater, isHeadOn);

        // Out from the corner: straight on between two sea tiles, or across the only one. Hills elsewhere may meet the sea at a cliff.
        int[] channel = [.. Enumerable.Range(0, (size - _OVERLAP) / 2).Select(step => ((size - BORDER_WIDTH - 1 - step) * size) + BORDER_WIDTH + (isHeadOn ? 0 : step))];

        foreach (long seed in Seeds)
        {
            BattleMapData sea = Generate(seed, map.Build(3, 1));

            Assert.That(Columns(sea, 0), Is.EqualTo(Columns(Generate(seed, map.Build(2, 1)), size - _OVERLAP)), $"Seed {seed}, west.");
            Assert.That(Rows(Generate(seed, map.Build(3, 2)), 0), Is.EqualTo(Rows(sea, size - _OVERLAP)), $"Seed {seed}, south.");

            foreach (int index in channel)
            {
                int[] neighbours = [index - 1, index + 1, index - size, index + size];

                Assert.That(neighbours.Select(next => sea.Altitudes[next] - sea.Altitudes[index]), Is.All.LessThan(3), $"Seed {seed}, tile {index}.");
            }
        }
    }

    [TestCase(BiomeType.Ocean, CampaignMapGeographyType.Flat, CampaignMapGeographyType.DeepWater, Description = "Untouched sea on a blank map is stored as Flat, and must not become dry land.")]
    [TestCase(BiomeType.Ocean, CampaignMapGeographyType.Unknown, CampaignMapGeographyType.DeepWater, Description = "Ocean with no geography is deep water.")]
    [TestCase(BiomeType.Coastal, CampaignMapGeographyType.Flat, CampaignMapGeographyType.ShallowWater, Description = "Coastal stored as Flat is shallow water, as painting it would have made it.")]
    public void WaterBiomeOnFlatGroundIsWater(BiomeType biome, CampaignMapGeographyType stored, CampaignMapGeographyType expected)
    {
        BattleMapData actual = Generate(1, Map().Fill(biome, stored).Set(3, 1, BiomeType.Grassland, CampaignMapGeographyType.Flat).Build(2, 2));
        BattleMapData water = Generate(1, Map().Fill(biome, expected).Set(3, 1, BiomeType.Grassland, CampaignMapGeographyType.Flat).Build(2, 2));

        Assert.Multiple(() =>
        {
            Assert.That(actual.Altitudes, Is.EqualTo(water.Altitudes));
            Assert.That(actual.Biomes, Is.EqualTo(water.Biomes));
        });
    }

    [TestCase(BiomeType.Ocean, CampaignMapGeographyType.Hilly, Description = "Hand-painted hills with a water biome still generate.")]
    [TestCase(BiomeType.Unknown, CampaignMapGeographyType.Unknown, Description = "An unpainted tile generates as flat land instead of failing the battle.")]
    [TestCase(BiomeType.Void, CampaignMapGeographyType.Flat, Description = "A Void tile still generates.")]
    [TestCase(BiomeType.Grassland, CampaignMapGeographyType.DeepWater, Description = "Hand-painted water with a land biome still generates.")]
    public void OddTilesStillGenerate(BiomeType biome, CampaignMapGeographyType geography)
    {
        CampaignNeighbourhood neighbourhood = Map().Fill(biome, geography).Build(2, 2);

        Assert.That(Generate(1, neighbourhood).Altitudes, Has.Length.EqualTo(size * size));

        if (geography == CampaignMapGeographyType.Unknown)
        {
            Assert.That(GenerateAltitudes(neighbourhood), Is.EqualTo(GenerateAltitudes(Map().Build(2, 2))));
        }
    }

    [Test, Description("A size that is all border has no land of its own to show, so it is refused.")]
    public void SizeWithNoInnerTilesIsRefused()
    {
        Assert.That(() => BattleMapGenerator.Generate(1, _OVERLAP, Map().Build(2, 2)), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }
}
