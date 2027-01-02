using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Tests.Features.ForceOrders.Movement;

/// <summary>
/// Pure unit tests for <see cref="BattleMovementRules"/>: what a step on the battle map costs, and when it is refused.
/// </summary>
/// <remarks>
/// The costs pinned here are the design decisions written in <c>docs/design/units/unit-movement.md</c>, under Tile cost and Terrain. Retune both together.
/// </remarks>
[TestFixture]
internal class BattleMovementRulesTests
{
    /// <summary>Enough movement that no step in these tests is refused for want of it.</summary>
    private const double _PLENTY = 20;

    private static readonly BattleMapBiomeType[] _SEA_GROUNDS = [BattleMapBiomeType.Coastal, BattleMapBiomeType.Ocean, BattleMapBiomeType.Shallows, BattleMapBiomeType.Reef];

    private static BattleMover Unit(
        MovementClass? movementClass = MovementClass.Foot,
        string[]? tags = null,
        double allowance = _PLENTY,
        double? remaining = null,
        DomainType domain = DomainType.Land,
        MovementMode mode = MovementMode.Normal)
    {
        return new BattleMover(domain, movementClass, tags ?? [], Allowance: Points(allowance), Remaining: Points(remaining ?? allowance), mode);
    }

    private static BattleMapTerrainTile Tile(BattleMapBiomeType ground = BattleMapBiomeType.Grassland, int altitude = 0, bool hasTree = false)
    {
        return new BattleMapTerrainTile(Id: 0, X: 0, Y: 0, BiomeType.Grassland, ground, altitude, hasTree);
    }

    private static BattleStepOutcome StepStraight(BattleMover unit, BattleMapTerrainTile origin, BattleMapTerrainTile target, double surcharge = 0)
    {
        return BattleMovementRules.EvaluateStep(unit, new BattleStep(origin, target with { X = 1 }), Points(surcharge));
    }

    /// <summary>What the design says a mode makes of a step that costs this much in Normal.</summary>
    private static double InMode(MovementMode mode, double normalCost)
    {
        return mode switch
        {
            MovementMode.ForcedMarch => normalCost * 0.75,
            MovementMode.Stealth => normalCost + 1,
            _ => normalCost
        };
    }

    private static BattleStepOutcome StepDiagonally(BattleMover unit, BattleMapTerrainTile origin, BattleMapTerrainTile target, BattleMapTerrainTile firstBeside, BattleMapTerrainTile secondBeside)
    {
        return BattleMovementRules.EvaluateStep(unit, new BattleStep(origin, target with { X = 1, Y = 1 }, (firstBeside with { X = 1 }, secondBeside with { Y = 1 })));
    }

    private static ScaledAmount Points(double points)
    {
        return ScaledAmount.FromDecimal((decimal)points);
    }

    /// <param name="cost">The expected cost, or null when the step should be refused.</param>
    private static void AssertCost(BattleStepOutcome outcome, double? cost)
    {
        if (cost is null)
        {
            Assert.That(outcome.IsAllowed, Is.False);
            Assert.That(outcome.Refusal!.IsRuleFault, Is.False);
            return;
        }

        Assert.That(outcome.Refusal, Is.Null);
        Assert.That(outcome.Cost, Is.EqualTo(Points(cost.Value)));
    }

    private static void AssertRefused(BattleStepOutcome outcome, string reason)
    {
        Assert.That(outcome.IsAllowed, Is.False);
        Assert.That(outcome.Cost, Is.Null);
        Assert.That(outcome.Refusal!.Reason, Is.EqualTo(reason));
    }

    [TestCase(BattleMapBiomeType.Desert, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Arid, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Ice, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Tundra, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Grassland, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Forest, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Jungle, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Woodland, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.SaltFlat, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Oasis, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.TallGrass, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Clearing, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Stream, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.Wadi, 1, 1, 1.5)]
    [TestCase(BattleMapBiomeType.Beach, 1, 1.5, 2)]
    [TestCase(BattleMapBiomeType.Scrub, 1, 1.5, 1.5)]
    [TestCase(BattleMapBiomeType.RockyShore, 1.5, 2, null)]
    [TestCase(BattleMapBiomeType.DuneSea, 1.5, 1.5, 3)]
    [TestCase(BattleMapBiomeType.DeepSnow, 2, 2, 3)]
    [TestCase(BattleMapBiomeType.Marsh, 2, null, null)]
    [TestCase(BattleMapBiomeType.SaltMarsh, 2, null, null)]
    [TestCase(BattleMapBiomeType.Bog, 2, null, null)]
    [TestCase(BattleMapBiomeType.Thicket, 2, 3, null)]
    [TestCase(BattleMapBiomeType.Mangrove, 3, null, null)]
    [TestCase(BattleMapBiomeType.CrevasseField, 3, null, null)]
    [Description("Each movement class pays the ground cost the design gives it, and is refused the ground the design closes to it.")]
    public void ShouldChargeTheDesignedGroundCost(BattleMapBiomeType ground, double? foot, double? mounted, double? wheeled)
    {
        Assert.Multiple(() =>
        {
            AssertCost(StepStraight(Unit(MovementClass.Foot), Tile(), Tile(ground)), foot);
            AssertCost(StepStraight(Unit(MovementClass.Mounted), Tile(), Tile(ground)), mounted);
            AssertCost(StepStraight(Unit(MovementClass.Wheeled), Tile(), Tile(ground)), wheeled);
        });
    }

    [Test, Description("A new movement class or ground cover that nobody gave a cost shows up here rather than as a Unit that mysteriously cannot move.")]
    public void ShouldHaveAnAnswerForEveryMovementClassOnEveryGround([Values] MovementClass movementClass, [Values] BattleMapBiomeType ground)
    {
        BattleStepOutcome outcome = StepStraight(Unit(movementClass), Tile(), Tile(ground));

        Assert.That(outcome.Refusal?.IsRuleFault ?? false, Is.False, outcome.Refusal?.Reason);
    }

    [TestCase(MovementClass.Foot, BattleMapBiomeType.Forest, 1.5)]
    [TestCase(MovementClass.Mounted, BattleMapBiomeType.Forest, 2)]
    [TestCase(MovementClass.Foot, BattleMapBiomeType.Thicket, 2)]
    [TestCase(MovementClass.Mounted, BattleMapBiomeType.Scrub, 2)]
    [TestCase(MovementClass.Mounted, BattleMapBiomeType.Thicket, 3)]
    [Description("Slow ground under a tree costs the higher of the two, never both, or wooded thicket would swallow a whole round.")]
    public void ShouldChargeOnlyTheHigherCostWhenTheGroundHasATree(MovementClass movementClass, BattleMapBiomeType ground, double cost)
    {
        AssertCost(StepStraight(Unit(movementClass), Tile(), Tile(ground, hasTree: true)), cost);
    }

    [Test, Description("Either the tree or the ground is enough to close a tile, whatever the other would have cost.")]
    public void ShouldRefuseTheTileWhenEitherTheTreeOrTheGroundIsClosed()
    {
        Assert.Multiple(() =>
        {
            AssertRefused(StepStraight(Unit(MovementClass.Wheeled), Tile(), Tile(hasTree: true)), "Cannot pass through trees.");
            AssertRefused(StepStraight(Unit(MovementClass.Mounted), Tile(), Tile(BattleMapBiomeType.SaltMarsh, hasTree: true)), "Cannot enter salt marsh.");
        });
    }

    [TestCase(BattleMapBiomeType.Ford, 1, 1, 1)]
    [TestCase(BattleMapBiomeType.MediumRiver, null, 2, 1)]
    [TestCase(BattleMapBiomeType.WaterBody, null, 2, 1)]
    [TestCase(BattleMapBiomeType.MajorRiver, null, null, 1)]
    [Description("Rivers and lakes ask what tags a Unit has and never its movement class, so every class gets the same answer.")]
    public void ShouldChargeForRiversAndLakesByTag(BattleMapBiomeType water, double? noTag, double? waterBorne, double? amphibious)
    {
        Assert.Multiple(() =>
        {
            foreach (MovementClass movementClass in Enum.GetValues<MovementClass>())
            {
                AssertCost(StepStraight(Unit(movementClass), Tile(), Tile(water, altitude: -1)), noTag);
                AssertCost(StepStraight(Unit(movementClass, [CapabilityTagCodes.WATER_BORNE]), Tile(), Tile(water, altitude: -1)), waterBorne);
                AssertCost(StepStraight(Unit(movementClass, [CapabilityTagCodes.AMPHIBIOUS]), Tile(), Tile(water, altitude: -1)), amphibious);
                AssertCost(StepStraight(Unit(movementClass, [CapabilityTagCodes.WATER_BORNE, CapabilityTagCodes.AMPHIBIOUS]), Tile(), Tile(water, altitude: -1)), amphibious);
            }
        });
    }

    [Test, Description("An overloaded swimmer loses its swimming but can still wade a ford.")]
    public void ShouldTreatADrownableUnitAsUnableToSwim()
    {
        BattleMover drownable = Unit(tags: [CapabilityTagCodes.WATER_BORNE, CapabilityTagCodes.DROWNABLE]);

        Assert.Multiple(() =>
        {
            AssertRefused(StepStraight(drownable, Tile(), Tile(BattleMapBiomeType.MediumRiver, altitude: -1)), "Carrying too much to swim.");
            AssertRefused(StepStraight(drownable, Tile(), Tile(BattleMapBiomeType.WaterBody)), "Carrying too much to swim.");
            AssertCost(StepStraight(drownable, Tile(), Tile(BattleMapBiomeType.Ford, altitude: -1)), 1);
        });
    }

    [Test, Description("An amphibious Unit does not swim like the others, so a heavy load takes nothing from it.")]
    public void ShouldLetAnAmphibiousUnitCrossWaterWhenItIsDrownable()
    {
        BattleMover unit = Unit(tags: [CapabilityTagCodes.WATER_BORNE, CapabilityTagCodes.AMPHIBIOUS, CapabilityTagCodes.DROWNABLE]);

        AssertCost(StepStraight(unit, Tile(), Tile(BattleMapBiomeType.MajorRiver, altitude: -2)), 1);
    }

    [Test, Description("The Player is told why the water stops the Unit, which differs between a river that can be swum and one that cannot.")]
    public void ShouldSayWhyWaterIsRefused()
    {
        Assert.Multiple(() =>
        {
            AssertRefused(StepStraight(Unit(), Tile(), Tile(BattleMapBiomeType.MediumRiver, altitude: -1)), "Cannot swim across a medium river.");
            AssertRefused(StepStraight(Unit(), Tile(), Tile(BattleMapBiomeType.WaterBody)), "Cannot swim across a lake.");
            AssertRefused(StepStraight(Unit(tags: [CapabilityTagCodes.CAN_LEARN_SWIMMING]), Tile(), Tile(BattleMapBiomeType.WaterBody)), SwimmingRules.NOT_LEARNED_MESSAGE);
            AssertRefused(StepStraight(Unit(), Tile(), Tile(BattleMapBiomeType.MajorRiver, altitude: -2)), "Cannot cross a major river.");
        });
    }

    [Test, Description("The water tags cover rivers and lakes only, so the sea stays closed to every land Unit.")]
    public void ShouldRefuseTheSeaWhateverTheTags([ValueSource(nameof(_SEA_GROUNDS))] BattleMapBiomeType sea)
    {
        AssertRefused(StepStraight(Unit(tags: [CapabilityTagCodes.WATER_BORNE, CapabilityTagCodes.AMPHIBIOUS]), Tile(), Tile(sea, altitude: -1)), "Cannot enter the sea.");
    }

    [Test, Description("The corner voids and unmapped ground hold nothing to stand on.")]
    public void ShouldRefuseGroundThatIsNotReal([Values(BattleMapBiomeType.Void, BattleMapBiomeType.Unknown)] BattleMapBiomeType ground)
    {
        AssertRefused(StepStraight(Unit(), Tile(), Tile(ground)), "This ground cannot be entered.");
    }

    [TestCase(1, 1, 1)]
    [TestCase(1, 2, 2)]
    [TestCase(1, 3, 3)]
    [TestCase(3, 2, 1)]
    [TestCase(3, 1, 1)]
    [Description("Climbing costs a point for each level, while going down costs the same as the flat.")]
    public void ShouldChargeForClimbingButNotForDescending(int from, int to, double cost)
    {
        AssertCost(StepStraight(Unit(), Tile(altitude: from), Tile(altitude: to)), cost);
    }

    [TestCase(-1)]
    [TestCase(-2)]
    [Description("Water is level with the ground however deep it is, so its bank is no higher than it looks.")]
    public void ShouldCountWaterAsLevelWithTheGround(int depth)
    {
        BattleMover unit = Unit(tags: [CapabilityTagCodes.AMPHIBIOUS]);
        BattleMapTerrainTile river = Tile(BattleMapBiomeType.MajorRiver, depth);

        Assert.Multiple(() =>
        {
            AssertCost(StepStraight(unit, river, Tile(altitude: 0)), 1);
            AssertCost(StepStraight(unit, river, Tile(altitude: 1)), 2);
            AssertCost(StepStraight(unit, Tile(altitude: 2), river), 1);
        });
    }

    [Test, Description("A lake on a hilltop lies at the hill's own height, so stepping into it from the shore is not a drop.")]
    public void ShouldLeaveARaisedLakeAtItsOwnHeight()
    {
        BattleMover swimmer = Unit(tags: [CapabilityTagCodes.WATER_BORNE]);

        Assert.Multiple(() =>
        {
            AssertCost(StepStraight(swimmer, Tile(altitude: 4), Tile(BattleMapBiomeType.WaterBody, altitude: 4)), 2);
            AssertCost(StepStraight(swimmer, Tile(BattleMapBiomeType.WaterBody, altitude: 4), Tile(altitude: 4)), 1);
        });
    }

    [Test, Description("Wheels manage one level but not two, whichever way the slope runs.")]
    public void ShouldRefuseWheelsOnASteepSlope()
    {
        BattleMover wheeled = Unit(MovementClass.Wheeled);

        Assert.Multiple(() =>
        {
            AssertCost(StepStraight(wheeled, Tile(altitude: 0), Tile(altitude: 1)), 2);
            AssertCost(StepStraight(wheeled, Tile(altitude: 1), Tile(altitude: 0)), 1);
            AssertRefused(StepStraight(wheeled, Tile(altitude: 0), Tile(altitude: 2)), "This slope is too steep for wheeled units.");
            AssertRefused(StepStraight(wheeled, Tile(altitude: 2), Tile(altitude: 0)), "This slope is too steep for wheeled units.");
        });
    }

    [Test, Description("Rock climbing opens the way up a cliff and abseiling the way down, and neither does the other's job.")]
    public void ShouldNeedTheMatchingTrainingWhenTheStepIsACliff([Values(MovementClass.Foot, MovementClass.Mounted)] MovementClass movementClass)
    {
        const string cannotClimb = "Cannot climb this cliff without rock climbing training.";
        const string cannotDescend = "Cannot descend this cliff without abseiling training.";

        BattleMover untrained = Unit(movementClass);
        BattleMover climber = Unit(movementClass, [CapabilityTagCodes.ROCK_CLIMBER]);
        BattleMover abseiler = Unit(movementClass, [CapabilityTagCodes.ABSEILER]);
        BattleMapTerrainTile foot = Tile(altitude: 1);
        BattleMapTerrainTile top = Tile(altitude: 4);

        Assert.Multiple(() =>
        {
            AssertRefused(StepStraight(untrained, foot, top), cannotClimb);
            AssertRefused(StepStraight(untrained, top, foot), cannotDescend);
            AssertCost(StepStraight(climber, foot, top), 4);
            AssertRefused(StepStraight(climber, top, foot), cannotDescend);
            AssertCost(StepStraight(abseiler, top, foot), 1);
            AssertRefused(StepStraight(abseiler, foot, top), cannotClimb);
        });
    }

    [Test, Description("No training gets wheels up or down a cliff.")]
    public void ShouldRefuseWheelsOnACliffWhateverTheTags()
    {
        BattleMover wheeled = Unit(MovementClass.Wheeled, [CapabilityTagCodes.ROCK_CLIMBER, CapabilityTagCodes.ABSEILER]);

        Assert.Multiple(() =>
        {
            AssertRefused(StepStraight(wheeled, Tile(altitude: 0), Tile(altitude: 3)), "Wheeled units cannot climb or descend cliffs.");
            AssertRefused(StepStraight(wheeled, Tile(altitude: 3), Tile(altitude: 0)), "Wheeled units cannot climb or descend cliffs.");
        });
    }

    [Test, Description("A stream at the top or the foot of a cliff makes it a waterfall, which no training can pass.")]
    public void ShouldRefuseAWaterfallWhateverTheTags()
    {
        BattleMover unit = Unit(tags: [CapabilityTagCodes.ROCK_CLIMBER, CapabilityTagCodes.ABSEILER, CapabilityTagCodes.AMPHIBIOUS]);
        BattleMapTerrainTile foot = Tile(altitude: 0);
        BattleMapTerrainTile top = Tile(altitude: 3);
        BattleMapTerrainTile streamAtFoot = Tile(BattleMapBiomeType.Stream, altitude: 0);
        BattleMapTerrainTile streamAtTop = Tile(BattleMapBiomeType.Stream, altitude: 3);

        Assert.Multiple(() =>
        {
            AssertRefused(StepStraight(unit, foot, streamAtTop), "A waterfall cannot be climbed or descended.");
            AssertRefused(StepStraight(unit, streamAtTop, foot), "A waterfall cannot be climbed or descended.");
            AssertRefused(StepStraight(unit, streamAtFoot, top), "A waterfall cannot be climbed or descended.");
            AssertRefused(StepStraight(unit, top, streamAtFoot), "A waterfall cannot be climbed or descended.");
        });
    }

    [Test, Description("A stream running down an ordinary slope is no waterfall, so it can be followed.")]
    public void ShouldAllowAStreamOnASlopeThatIsNotACliff()
    {
        AssertCost(StepStraight(Unit(), Tile(BattleMapBiomeType.Stream, altitude: 0), Tile(BattleMapBiomeType.Stream, altitude: 2)), 3);
    }

    [Test, Description("A diagonal costs no more than a straight step onto the same tile.")]
    public void ShouldChargeADiagonalTheSameAsAStraightStep()
    {
        AssertCost(StepDiagonally(Unit(), Tile(), Tile(BattleMapBiomeType.Marsh, altitude: 1), Tile(), Tile()), 3);
    }

    [Test, Description("A Unit cannot squeeze between two closed tiles, but one open tile leaves it a way round the corner.")]
    public void ShouldRefuseADiagonalOnlyWhenBothTilesBesideItAreClosed()
    {
        const string cannotSqueeze = "Cannot squeeze between two tiles that are both closed.";

        BattleMapTerrainTile river = Tile(BattleMapBiomeType.MediumRiver, altitude: -1);
        BattleMapTerrainTile cliff = Tile(altitude: 3);

        Assert.Multiple(() =>
        {
            AssertRefused(StepDiagonally(Unit(), Tile(), Tile(), river, river), cannotSqueeze);
            AssertRefused(StepDiagonally(Unit(), Tile(), Tile(), cliff, cliff), cannotSqueeze);
            AssertRefused(StepDiagonally(Unit(), Tile(), Tile(), river, cliff), cannotSqueeze);
            AssertCost(StepDiagonally(Unit(), Tile(), Tile(), river, Tile()), 1);
            AssertCost(StepDiagonally(Unit(), Tile(), Tile(), Tile(), cliff), 1);
        });
    }

    [Test, Description("The tiles beside a diagonal are judged for the Unit taking it, so one that could enter them is not held back.")]
    public void ShouldJudgeTheTilesBesideADiagonalByTheUnitsOwnTags()
    {
        BattleMapTerrainTile river = Tile(BattleMapBiomeType.MediumRiver, altitude: -1);

        AssertCost(StepDiagonally(Unit(tags: [CapabilityTagCodes.WATER_BORNE]), Tile(), Tile(), river, river), 1);
    }

    [Test, Description("The Unit never enters the tiles beside a diagonal, so it need not be able to afford them.")]
    public void ShouldIgnoreWhatTheTilesBesideADiagonalWouldCost()
    {
        BattleMapTerrainTile crevasses = Tile(BattleMapBiomeType.CrevasseField);

        AssertCost(StepDiagonally(Unit(allowance: 6, remaining: 1), Tile(), Tile(), crevasses, crevasses), 1);
    }

    [Test, Description("Leaving out the tiles beside a diagonal would silently skip the corner rule, so it is a fault in the caller.")]
    public void ShouldThrowWhenADiagonalComesWithoutTheTilesBesideIt()
    {
        BattleStep step = new(Tile(), Tile() with { X = 1, Y = 1 });

        Assert.That(() => BattleMovementRules.EvaluateStep(Unit(), step), Throws.ArgumentException);
    }

    [Test, Description("A Unit needs the whole cost of a step, and can spend its very last point on one.")]
    public void ShouldRefuseAStepTheUnitCannotAfford()
    {
        Assert.Multiple(() =>
        {
            AssertCost(StepStraight(Unit(allowance: 6, remaining: 3), Tile(), Tile(BattleMapBiomeType.CrevasseField)), 3);
            AssertRefused(StepStraight(Unit(allowance: 6, remaining: 1.5), Tile(), Tile(BattleMapBiomeType.CrevasseField)), "Insufficient movement points remain. Need: 3, Have: 1.5");
            AssertRefused(StepStraight(Unit(allowance: 6, remaining: 0.5), Tile(), Tile()), "Insufficient movement points remain. Need: 1, Have: 0.5");
            AssertRefused(StepStraight(Unit(allowance: 6, remaining: 0), Tile(), Tile()), "Insufficient movement points remain. Need: 1, Have: 0");
        });
    }

    [TestCase(1, BattleMapBiomeType.Marsh, 1)]
    [TestCase(0.5, BattleMapBiomeType.Grassland, 0.5)]
    [TestCase(1, BattleMapBiomeType.Grassland, 1)]
    [Description("A Unit too slow for the ground can still take one step a round, paying everything it has, or settlers could never leave a valley.")]
    public void ShouldAllowOneStepWhenTheUnitHasItsFullAllowance(double allowance, BattleMapBiomeType ground, double cost)
    {
        AssertCost(StepStraight(Unit(allowance: allowance), Tile(), Tile(ground)), cost);
    }

    [Test, Description("The mode changes what the ground, tree and climb cost together, and leaves alone the surcharge a split adds.")]
    public void ShouldApplyTheModeToTheWholeStepButNotTheSurcharge([Values] MovementMode mode, [Values(0, 1, 2)] int levelsClimbed, [Values] bool hasTree, [Values(0, 1)] double surcharge)
    {
        double normalCost = (hasTree ? 1.5 : 1) + levelsClimbed;

        AssertCost(StepStraight(Unit(mode: mode), Tile(), Tile(altitude: levelsClimbed, hasTree: hasTree), surcharge), InMode(mode, normalCost) + surcharge);
    }

    [Test, Description("No mode can strand a Unit that has not moved yet, which pays the step's cost or everything it has, whichever is less.")]
    public void ShouldAllowOneStepWithAFullAllowanceInEveryMode([Values] MovementMode mode, [Values(0.5, 1, 1.5, 6)] double allowance, [Values(0, 2)] int levelsClimbed)
    {
        AssertCost(StepStraight(Unit(allowance: allowance, mode: mode), Tile(), Tile(altitude: levelsClimbed)), Math.Min(allowance, InMode(mode, 1 + levelsClimbed)));
    }

    [Test, Description("The full-allowance exception forgives a price, never closed ground.")]
    public void ShouldStillRefuseClosedGroundWhenTheUnitHasItsFullAllowance()
    {
        AssertRefused(StepStraight(Unit(MovementClass.Mounted, allowance: 1), Tile(), Tile(BattleMapBiomeType.Marsh)), "Cannot enter marsh.");
    }

    [Test, Description("A Unit with no allowance always has all of it, so the full-allowance exception must not set it moving.")]
    public void ShouldRefuseEveryStepWhenTheAllowanceIsZero()
    {
        AssertRefused(StepStraight(Unit(allowance: 0), Tile(), Tile()), "Carrying too much to move.");
    }

    [Test, Description("Closed ground is reported before a lack of movement, or the Player would wait a round only to be refused again.")]
    public void ShouldReportClosedGroundWhenTheUnitIsAlsoOutOfMovement()
    {
        AssertRefused(StepStraight(Unit(allowance: 6, remaining: 0), Tile(), Tile(BattleMapBiomeType.Ocean, altitude: -2)), "Cannot enter the sea.");
    }

    [Test, Description("Ships and aircraft have no battle map rules yet, so they stay put rather than borrowing the rules for land.")]
    public void ShouldRefuseEveryDomainButLand([Values(DomainType.Water, DomainType.BelowWater, DomainType.Air, DomainType.NearEarthOrbit)] DomainType domain)
    {
        AssertRefused(StepStraight(Unit(movementClass: null, domain: domain), Tile(), Tile()), "Only land units can move on the battle map for now.");
    }

    [Test, Description("A land Unit always has a movement class, so one without is broken data the caller should log rather than a move the Player got wrong.")]
    public void ShouldReportAFaultWhenALandUnitHasNoMovementClass()
    {
        BattleStepOutcome outcome = StepStraight(Unit(movementClass: null), Tile(), Tile());

        Assert.That(outcome.Refusal?.IsRuleFault, Is.True);
    }

    [TestCase(BattleMapBiomeType.Grassland, 0, 0, false, 1)]
    [TestCase(BattleMapBiomeType.Grassland, 0, 1, false, 2)]
    [TestCase(BattleMapBiomeType.Grassland, 1, 0, false, 1)]
    [TestCase(BattleMapBiomeType.Forest, 0, 0, true, 1.5)]
    [TestCase(BattleMapBiomeType.Thicket, 0, 0, true, 2)]
    [TestCase(BattleMapBiomeType.Marsh, 0, 1, false, 3)]
    [TestCase(BattleMapBiomeType.CrevasseField, 0, 2, false, 5)]
    [Description("The design's worked examples for a spearman, where ground, trees and climbing meet in one step.")]
    public void ShouldMatchTheWorkedExamplesForASpearman(BattleMapBiomeType ground, int from, int to, bool hasTree, double cost)
    {
        AssertCost(StepStraight(Unit(allowance: 6), Tile(altitude: from), Tile(ground, to, hasTree)), cost);
    }
}
