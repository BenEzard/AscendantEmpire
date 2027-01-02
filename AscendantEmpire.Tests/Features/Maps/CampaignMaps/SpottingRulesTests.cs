using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.Maps.CampaignMaps;

/// <summary>
/// Pure unit tests for <see cref="SpottingRules"/>: the chance of spotting a Force, and the seeded roll against it.
/// </summary>
/// <remarks>
/// The calibration cases are the table in "The chance of being spotted" in <c>docs/design/campaign-map/vision.md</c>, computed to four places. A change to
/// any constant fails them, which is the point: the table is the design.
/// </remarks>
[TestFixture]
internal class SpottingRulesTests
{
    private const long _GAME_SEED = 12_345;
    private const long _DETECTION = 1_000;

    [TestCase(10, BiomeType.Grassland, false, 100, 1, 0.03504, Description = "10 troops on open ground, watched by 100 troops one tile away.")]
    [TestCase(100, BiomeType.Grassland, false, 100, 1, 0.30000, Description = "The calibration point: 100 troops on open ground, watched by 100 troops one tile away.")]
    [TestCase(300, BiomeType.Grassland, false, 100, 1, 0.65700, Description = "300 troops on open ground, watched by 100 troops one tile away.")]
    [TestCase(1_000, BiomeType.Grassland, false, 100, 1, 0.97175, Description = "1,000 troops on open ground, watched by 100 troops one tile away.")]
    [TestCase(100, BiomeType.Grassland, true, 100, 1, 0.16334, Description = "100 troops that took no actions, on open ground.")]
    [TestCase(100, BiomeType.Forest, true, 100, 1, 0.06890, Description = "100 troops that took no actions, in forest.")]
    [TestCase(100, BiomeType.Grassland, false, 300, 1, 0.46086, Description = "100 troops watched by 300 troops one tile away.")]
    [TestCase(100, BiomeType.Grassland, false, 100, 0, 0.39614, Description = "100 troops watched from the same tile.")]
    [TestCase(100, BiomeType.Grassland, false, 100, 3, 0.18608, Description = "100 troops watched from three tiles away.")]
    [TestCase(1_000, BiomeType.Forest, true, 100, 1, 0.51000, Description = "1,000 troops that took no actions, in forest.")]
    public void ShouldMatchTheVisionCalibration(int troops, BiomeType biome, bool tookNoActions, int watchingTroops, int distance, double expected)
    {
        SpottingSubject subject = Subject(biome, CampaignMapGeographyType.Flat, Unit(troops, tookNoActions: tookNoActions));

        double chance = SpottingRules.ChanceOfBeingSpotted(subject, [Watcher(watchingTroops, distance)]);

        Assert.That(chance, Is.EqualTo(expected).Within(0.0001));
    }

    [Test, Description("The wounded are still there to be seen, so injured troops count towards exposure exactly as healthy ones do.")]
    public void ShouldCountInjuredTroopsTowardsExposure()
    {
        double mixed = SpottingRules.ExposureOf(Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(50, injured: 50)));
        double healthy = SpottingRules.ExposureOf(Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(100)));

        Assert.That(mixed, Is.EqualTo(healthy));
    }

    [Test, Description("The wounded are not on lookout, so only an Observer's healthy troops watch.")]
    public void ShouldWatchWithHealthyTroopsOnly()
    {
        Assert.That(SpottingRules.PooledWatching([Watcher(100, 1)]), Is.EqualTo(100).Within(0.0001));
    }

    [Test, Description("A Structure has no troops of its own and watches as 50, whatever its Detection, which scales the chance separately.")]
    public void ShouldWatchFromAStructureAsFiftyTroops()
    {
        var watchtower = new SpottingWatcher(RecordType.Structure, HealthyTroops: null, Detection: 2_000, Distance: 1, MovementModes.None);

        Assert.That(SpottingRules.PooledWatching([watchtower]), Is.EqualTo(50).Within(0.0001));
    }

    [Test, Description("Detection multiplies the chance rather than sitting under the square root, so one scout with Detection 10 watches like 100 ordinary troops.")]
    public void ShouldLetOneScoutWatchLikeAHundredTroops()
    {
        SpottingSubject subject = Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(100));

        double chance = SpottingRules.ChanceOfBeingSpotted(subject, [Watcher(1, distance: 1, detection: 10_000)]);

        Assert.That(chance, Is.EqualTo(0.30000).Within(0.0001));
    }

    [Test, Description("Watchers pool their troops but look with the sharpest eyes among them, so a scout attached to an army raises the whole army's watch.")]
    public void ShouldLookWithTheBestDetectionAmongTheWatchers()
    {
        SpottingSubject subject = Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(100));

        double chance = SpottingRules.ChanceOfBeingSpotted(subject, [Watcher(1, distance: 1, detection: 10_000), Watcher(99, distance: 1)]);

        Assert.That(chance, Is.EqualTo(0.97175).Within(0.0001));
    }

    [Test, Description("An Observer with no healthy troops is not keeping watch, so its Detection lends nothing to the others.")]
    public void ShouldNotLookWithTheDetectionOfAnObserverWithNoHealthyTroops()
    {
        SpottingSubject subject = Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(100));

        double chance = SpottingRules.ChanceOfBeingSpotted(subject, [Watcher(0, distance: 1, detection: 10_000), Watcher(100, distance: 1)]);

        Assert.That(chance, Is.EqualTo(0.30000).Within(0.0001));
    }

    [TestCase(0, _DETECTION, Description = "An Observer with no healthy troops is not keeping watch, so alone it spots nobody.")]
    [TestCase(100, 0, Description = "An Observer with no Detection adds nothing, so alone it spots nobody.")]
    public void ShouldNeverSpotWhenNobodyIsKeepingWatch(int healthyTroops, long detection)
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (bool conspicuous in (bool[])[false, true])
            {
                SpottingSubject subject = Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(1_000, conspicuous: conspicuous));

                Assert.That(SpottingRules.ChanceOfBeingSpotted(subject, [Watcher(healthyTroops, distance: 1, detection)]), Is.Zero, $"Conspicuous: {conspicuous}");
            }
        }
    }

    [Test, Description("A conspicuous Force somebody is keeping watch on is spotted for certain, whatever its size or cover.")]
    public void ShouldSpotAConspicuousForceForCertain()
    {
        SpottingSubject settlers = Subject(BiomeType.Jungle, CampaignMapGeographyType.Hilly, Unit(5, tookNoActions: true, conspicuous: true));

        Assert.That(SpottingRules.ChanceOfBeingSpotted(settlers, [Watcher(10, 4)]), Is.EqualTo(1.0));
    }

    [Test, Description("A Command is conspicuous when any member is, because the whole Command is seen when any part of it is.")]
    public void ShouldSpotACommandWithAConspicuousMemberForCertain()
    {
        SpottingSubject command = Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(100), Unit(5, conspicuous: true));

        Assert.That(SpottingRules.ChanceOfBeingSpotted(command, [Watcher(100, 1)]), Is.EqualTo(1.0));
    }

    [Test, Description("The design multiplier has a floor, so no amount of camouflage makes a Force vanish entirely and piling on more past it hides nothing further.")]
    public void ShouldFloorTheDesignMultiplier()
    {
        double heavilyCamouflaged = SpottingRules.ExposureOf(Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(100, totalVisibility: -5_000)));
        double furtherCamouflaged = SpottingRules.ExposureOf(Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(100, totalVisibility: -50_000)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(heavilyCamouflaged, Is.GreaterThan(0));
            Assert.That(furtherCamouflaged, Is.EqualTo(heavilyCamouflaged));
        }
    }

    [Test, Description("A Command took no actions only if every member did, since one Unit acting is enough to draw the eye to all of them.")]
    public void ShouldHalveACommandsExposureOnlyWhenNoMemberActed()
    {
        double oneActed = SpottingRules.ExposureOf(Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(50, tookNoActions: true), Unit(50)));
        double noneActed = SpottingRules.ExposureOf(Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(50, tookNoActions: true), Unit(50, tookNoActions: true)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(oneActed, Is.EqualTo(100).Within(0.0001));
            Assert.That(noneActed, Is.EqualTo(50).Within(0.0001));
        }
    }

    [Test, Description("Hilly ground multiplies on top of the biome's cover, so a hilly forest hides better than either alone.")]
    public void ShouldMultiplyHillyGroundOnTopOfTheBiome()
    {
        double hillyForest = SpottingRules.ExposureOf(Subject(BiomeType.Forest, CampaignMapGeographyType.Hilly, Unit(100)));
        double flatForest = SpottingRules.ExposureOf(Subject(BiomeType.Forest, CampaignMapGeographyType.Flat, Unit(100)));
        double hillyGrassland = SpottingRules.ExposureOf(Subject(BiomeType.Grassland, CampaignMapGeographyType.Hilly, Unit(100)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(hillyForest, Is.LessThan(flatForest));
            Assert.That(hillyForest, Is.LessThan(hillyGrassland));
        }
    }

    [Test, Description("Mountainous ground hides a Force better than flat ground does, which only a flier can be standing on.")]
    public void ShouldLowerExposureOnMountainousGround()
    {
        double mountainous = SpottingRules.ExposureOf(Subject(BiomeType.Grassland, CampaignMapGeographyType.Mountainous, Unit(100)));
        double flat = SpottingRules.ExposureOf(Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(100)));

        Assert.That(mountainous, Is.LessThan(flat));
    }

    [Test, Description("The roll is seeded from the Game, the Round, the coalition and the Force, so asking twice gives the same answer and a re-run never changes a result.")]
    public void ShouldRollTheSameWayForTheSameInputs()
    {
        SpottingSubject subject = Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(100));
        SpottingWatcher[] watchers = [Watcher(100, 1)];

        bool[] first = [.. Enumerable.Range(1, 50).Select(round => SpottingRules.IsSpotted(_GAME_SEED, round, coalitionKey: 7, subject, watchers))];
        bool[] second = [.. Enumerable.Range(1, 50).Select(round => SpottingRules.IsSpotted(_GAME_SEED, round, coalitionKey: 7, subject, watchers))];

        Assert.That(second, Is.EqualTo(first));
    }

    [Test, Description("Across Rounds the roll succeeds at about the chance it was given, so the seed varies by Round rather than fixing one outcome forever.")]
    public void ShouldSucceedAtAboutTheChanceAcrossRounds()
    {
        SpottingSubject subject = Subject(BiomeType.Grassland, CampaignMapGeographyType.Flat, Unit(100));
        SpottingWatcher[] watchers = [Watcher(100, 1)];

        int successes = Enumerable.Range(1, 200).Count(round => SpottingRules.IsSpotted(_GAME_SEED, round, coalitionKey: 7, subject, watchers));

        Assert.That(successes, Is.InRange(40, 80), "A 30% chance over 200 Rounds.");
    }

    [Test, Description("Of any two modes a Force counts as being in, the more visible sets its exposure and the lower sets its Detection, and Unafraid is spotted for certain.")]
    public void ShouldUseTheMostVisibleModeAndTheLowestDetection([Values] MovementMode first, [Values] MovementMode second)
    {
        Dictionary<MovementMode, (double Exposure, double Detection)> factors = new()
        {
            [MovementMode.Normal] = (1, 1),
            [MovementMode.ForcedMarch] = (2, 0.5),
            [MovementMode.Stealth] = (0.4, 1),
            [MovementMode.Unafraid] = (1, 1)
        };

        MovementModes modes = Enum.Parse<MovementModes>(first.ToString()) | Enum.Parse<MovementModes>(second.ToString());
        SpottingSubject normal = Subject(BiomeType.Forest, CampaignMapGeographyType.Hilly, Unit(100, tookNoActions: true));
        SpottingSubject subject = normal with { Modes = modes };

        using (Assert.EnterMultipleScope())
        {
            Assert.That(SpottingRules.BestDetection([Watcher(100, 1) with { Modes = modes }]), Is.EqualTo(Math.Min(factors[first].Detection, factors[second].Detection)).Within(0.0001));

            if (modes.HasFlag(MovementModes.Unafraid))
            {
                Assert.That(SpottingRules.ChanceOfBeingSpotted(subject, [Watcher(1, 4)]), Is.EqualTo(1.0));
            }
            else
            {
                Assert.That(SpottingRules.ExposureOf(subject), Is.EqualTo(SpottingRules.ExposureOf(normal) * Math.Max(factors[first].Exposure, factors[second].Exposure)).Within(0.0001));
            }
        }
    }

    [Test, Description("The conspicuous tag beats every mode, so no mode hides a Force carrying it.")]
    public void ShouldSpotAConspicuousForceWhateverItsMode([Values] MovementModes mode)
    {
        SpottingSubject settlers = Subject(BiomeType.Jungle, CampaignMapGeographyType.Hilly, Unit(5, conspicuous: true)) with { Modes = mode };

        Assert.That(SpottingRules.ChanceOfBeingSpotted(settlers, [Watcher(10, 4)]), Is.EqualTo(1.0));
    }

    private static SpottingUnit Unit(int healthy, int injured = 0, long totalVisibility = 0, bool conspicuous = false, bool tookNoActions = false)
    {
        return new SpottingUnit(healthy, injured, totalVisibility, conspicuous, tookNoActions);
    }

    private static SpottingSubject Subject(BiomeType biome, CampaignMapGeographyType geography, params SpottingUnit[] units)
    {
        return new SpottingSubject(CommandId: 1, biome, geography, units, MovementModes.Normal);
    }

    private static SpottingWatcher Watcher(int healthyTroops, int distance, long detection = _DETECTION)
    {
        return new SpottingWatcher(RecordType.Unit, healthyTroops, detection, distance, MovementModes.Normal);
    }
}
