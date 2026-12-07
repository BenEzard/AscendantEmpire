using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Tests.Features.ForceOrders.ContextActions;

/// <summary>
/// Pure unit tests for <see cref="TakeResourcesRules"/> — the arithmetic behind how much a Force takes and what it turns into.
/// </summary>
/// <remarks>
/// These are the numbers the button, the dialog's promise and the write all read, so an error here would be an error the player sees twice: once as a
/// promise and once as a different outcome.
/// </remarks>
[TestFixture]
internal class TakeResourcesRulesTests
{
    /// <summary>A foodstuff, which weighs one by the calibration every other weight is priced against.</summary>
    private const long _FOODSTUFF_WEIGHT = 1_000;

    /// <summary>A log: ten individuals to one of them.</summary>
    private const long _LOG_WEIGHT = 30_000;

    /// <summary>1.0 of the Asset per unit of the resource, so a unit of the resource weighs what its Asset weighs.</summary>
    private const long _ONE_PER_UNIT = 1_000;

    /// <summary>A budget far past anything these cases carry, for a Force whose own room is what is under test rather than whether it was priced at all.</summary>
    private const long _AMPLE_CAPACITY = 1_000_000;

    private static TakeableMapResourceYield Yield(long amountPerUnit, long carryingWeight, int assetId = 1)
    {
        return new TakeableMapResourceYield(assetId, $"Asset {assetId}", amountPerUnit, carryingWeight);
    }

    #region Weight per resource unit

    [Test, Description("A resource is charged in units and a capacity is a weight, so one unit's weight is its yield's rate priced at its Asset's own weight.")]
    public void ShouldWeighAResourceUnitAtItsYieldsRate()
    {
        // Two of the Asset per unit, each weighing one.
        long weight = TakeResourcesRules.CalculateWeightPerResourceUnitRaw([Yield(2 * _ONE_PER_UNIT, _FOODSTUFF_WEIGHT)]);

        Assert.That(weight, Is.EqualTo(ScaledAmount.FromWhole(2).RawValue));
    }

    [Test, Description("Every yield the Player receives has to be carried home, so a unit's weight is the sum across them rather than the heaviest of them.")]
    public void ShouldSumTheWeightOfEveryYield()
    {
        long weight = TakeResourcesRules.CalculateWeightPerResourceUnitRaw(
        [
            Yield(_ONE_PER_UNIT, _FOODSTUFF_WEIGHT),
            Yield(_ONE_PER_UNIT / 2, _LOG_WEIGHT, assetId: 2)
        ]);

        Assert.That(weight, Is.EqualTo(ScaledAmount.FromWhole(16).RawValue), "One foodstuff plus half a log.");
    }

    [Test, Description("A weightless yield costs a hold nothing, so it must add nothing rather than reading as a fault or a default.")]
    public void ShouldWeighNothingForAWeightlessYield()
    {
        Assert.That(TakeResourcesRules.CalculateWeightPerResourceUnitRaw([Yield(_ONE_PER_UNIT, 0)]), Is.Zero);
    }

    [Test, Description("A rate and a weight that multiply out below the smallest weight there is must still cost something, or the unit reads as weightless and wins a Force the whole patch.")]
    public void ShouldRoundAVanishinglySmallUnitWeightUp()
    {
        // A hundredth of the Asset per unit at nine hundredths of a weight each: 0.0009 in all, finer than a raw weight can hold.
        long weight = TakeResourcesRules.CalculateWeightPerResourceUnitRaw([Yield(10, 90)]);

        Assert.That(weight, Is.EqualTo(1), "Rounded up to the smallest weight there is, which holds the bound at or above what the credit will weigh.");
    }

    #endregion

    #region Units affordable

    [Test, Description("The whole of a take's size is what the Force can still carry, converted from a weight into the units the patch is charged in.")]
    public void ShouldAffordTheBudgetDividedByTheUnitWeight()
    {
        long affordable = TakeResourcesRules.CalculateUnitsAffordableRaw(
            capacityRaw: _AMPLE_CAPACITY,
            freeCapacityRaw: ScaledAmount.FromWhole(30).RawValue,
            weightPerResourceUnitRaw: _LOG_WEIGHT);

        Assert.That(affordable, Is.EqualTo(ScaledAmount.FromWhole(1).RawValue), "A budget of thirty buys one log.");
    }

    [Test, Description("A part unit is floored away, since the handler charges the patch in raw and reports whole units - so a fraction would be banked and never reported.")]
    public void ShouldFloorAnAffordableShareToWholeUnits()
    {
        // Two hundred against a log's thirty is six and two thirds.
        long affordable = TakeResourcesRules.CalculateUnitsAffordableRaw(
            capacityRaw: _AMPLE_CAPACITY,
            freeCapacityRaw: ScaledAmount.FromWhole(200).RawValue,
            weightPerResourceUnitRaw: _LOG_WEIGHT);

        Assert.That(affordable, Is.EqualTo(ScaledAmount.FromWhole(6).RawValue));
    }

    [Test, Description("A Force with no room, or with bad data behind its budget, takes nothing rather than a negative or a default share.")]
    [TestCase(0L, Description = "A full hold.")]
    [TestCase(-5_000L, Description = "Bad data, which must not invert into a credit.")]
    public void ShouldAffordNothingWithoutRoom(long freeCapacityRaw)
    {
        long affordable = TakeResourcesRules.CalculateUnitsAffordableRaw(
            capacityRaw: _AMPLE_CAPACITY,
            freeCapacityRaw: freeCapacityRaw,
            weightPerResourceUnitRaw: _LOG_WEIGHT);

        Assert.That(affordable, Is.Zero);
    }

    [Test, Description("A resource that costs nothing to carry is bounded only by the patch, so the budget must not divide by a zero weight.")]
    public void ShouldAffordEverythingWhenTheUnitIsWeightless()
    {
        long affordable = TakeResourcesRules.CalculateUnitsAffordableRaw(
            capacityRaw: _AMPLE_CAPACITY,
            freeCapacityRaw: ScaledAmount.FromWhole(30).RawValue,
            weightPerResourceUnitRaw: 0);

        Assert.That(affordable, Is.EqualTo(long.MaxValue));
    }

    [Test, Description("A full hold is no bar to a resource that costs nothing to carry, since the credit adds no weight for the budget to refuse.")]
    public void ShouldAffordAWeightlessResourceWithAFullHold()
    {
        long affordable = TakeResourcesRules.CalculateUnitsAffordableRaw(
            capacityRaw: _AMPLE_CAPACITY,
            freeCapacityRaw: 0,
            weightPerResourceUnitRaw: 0);

        Assert.That(affordable, Is.EqualTo(long.MaxValue));
    }

    [Test, Description("A Force the capacity read could never price carries nothing of anything, so a weightless resource must not hand it an unbounded share.")]
    public void ShouldAffordNothingForAnUnpricedForce()
    {
        long affordable = TakeResourcesRules.CalculateUnitsAffordableRaw(capacityRaw: 0, freeCapacityRaw: 0, weightPerResourceUnitRaw: 0);

        Assert.That(affordable, Is.Zero);
    }

    [Test, Description("The multiply is widened precisely so a large budget against a light unit cannot wrap into a negative share.")]
    public void ShouldAffordALargeShareWithoutOverflowing()
    {
        // A budget whose raw value times the scale passes long.MaxValue by three orders of magnitude.
        long affordable = TakeResourcesRules.CalculateUnitsAffordableRaw(
            capacityRaw: long.MaxValue / 1_000,
            freeCapacityRaw: long.MaxValue / 1_000,
            weightPerResourceUnitRaw: _FOODSTUFF_WEIGHT);

        Assert.That(affordable, Is.GreaterThan(0));
    }

    #endregion

    #region Asset amount

    [Test, Description("A yield's rate is itself fixed-point, so the scale has to come back out of the product or every take would credit a thousandfold.")]
    public void ShouldPriceATakeAtTheYieldsRate()
    {
        // 10 whole units taken, at 2.5 of the Asset per unit.
        long amount = TakeResourcesRules.CalculateAssetAmountRaw(10 * ScaledAmount.Scale, (long)(2.5 * ScaledAmount.Scale));

        Assert.That(amount, Is.EqualTo(25 * ScaledAmount.Scale));
    }

    [Test, Description("A Force allotted nothing, or a yield rated at nothing, must credit nothing rather than a rounding artefact.")]
    [TestCase(0L, 1_000L, Description = "Nothing taken.")]
    [TestCase(1_000L, 0L, Description = "A yield that gives nothing.")]
    [TestCase(-1_000L, 1_000L, Description = "Bad data, which must not invert into a credit.")]
    public void ShouldPriceNothingWhenEitherFigureIsNotPositive(long unitsTakenRaw, long amountPerUnit)
    {
        Assert.That(TakeResourcesRules.CalculateAssetAmountRaw(unitsTakenRaw, amountPerUnit), Is.Zero);
    }

    [Test, Description("The multiply is widened to Int128 precisely so a legitimate quantity at a legitimate rate cannot wrap into a negative balance.")]
    public void ShouldPriceALargeTakeWithoutOverflowing()
    {
        // A million whole units at 1,000 per unit: the unwidened product passes long.MaxValue by three orders of magnitude.
        long amount = TakeResourcesRules.CalculateAssetAmountRaw(1_000_000L * ScaledAmount.Scale, 1_000L * ScaledAmount.Scale);

        Assert.That(amount, Is.EqualTo(1_000_000_000L * ScaledAmount.Scale));
    }

    #endregion

    #region Planning shares

    /// <summary>A priced Force with room for this many whole units of a foodstuff resource.</summary>
    /// <remarks>Its budget is ample whatever its room, so a Force with none reads as a full hold rather than as one the capacity read never priced.</remarks>
    private static TakeResourcesTaker Taker(int unitInstanceId, int freeUnits)
    {
        return new TakeResourcesTaker(unitInstanceId, $"Force {unitInstanceId}", _AMPLE_CAPACITY, ScaledAmount.FromWhole(freeUnits).RawValue);
    }

    /// <summary>
    /// What a Force with room for this many units carries away, raw.
    /// </summary>
    /// <remarks>
    /// These cases plan against a resource of one foodstuff at 1.0 per unit, so a unit weighs one and a budget reads as the units themselves. That keeps
    /// them about how a patch divides between Forces rather than about the conversion, which is pinned above.
    /// </remarks>
    private static long Carries(int freeUnits)
    {
        return ScaledAmount.FromWhole(freeUnits).RawValue;
    }

    private static IReadOnlyList<TakeResourcesShare> PlanShares(IReadOnlyCollection<TakeResourcesTaker> takers, long availableRaw)
    {
        return TakeResourcesRules.PlanShares(takers, availableRaw, _FOODSTUFF_WEIGHT);
    }

    [Test, Description("One Force on a plentiful patch takes everything it can carry, which is the ordinary case the figures above describe.")]
    public void ShouldGiveALoneForceEverythingItCanCarry()
    {
        IReadOnlyList<TakeResourcesShare> shares = PlanShares([Taker(7, 10)], Carries(10) * 100);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(shares, Has.Exactly(1).Items);
            Assert.That(shares[0].UnitsTakenRaw, Is.EqualTo(Carries(10)));
        }
    }

    [Test, Description("A patch smaller than one Force can carry is emptied, not overdrawn, since the quantity is what the handler then decrements.")]
    public void ShouldClampAShareToWhatThePatchHolds()
    {
        long available = Carries(10) / 4;

        IReadOnlyList<TakeResourcesShare> shares = PlanShares([Taker(7, 10)], available);

        Assert.That(shares[0].UnitsTakenRaw, Is.EqualTo(available), "The patch's own remainder is taken raw rather than floored.");
    }

    [Test, Description("A Force with a full hold is bounded by its own load rather than by the patch, so it comes away with nothing from a plentiful one.")]
    public void ShouldGiveAFullForceNothing()
    {
        IReadOnlyList<TakeResourcesShare> shares = PlanShares([Taker(7, 0)], Carries(100));

        Assert.That(shares[0].UnitsTakenRaw, Is.Zero);
    }

    [Test, Description("A Force's room is its own, so a selection of unequal holds divides a patch unequally rather than levelling it.")]
    public void ShouldBoundEachForceByItsOwnRoom()
    {
        IReadOnlyList<TakeResourcesShare> shares = PlanShares([Taker(1, 10), Taker(2, 2)], Carries(100));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(shares[0].UnitsTakenRaw, Is.EqualTo(Carries(10)));
            Assert.That(shares[1].UnitsTakenRaw, Is.EqualTo(Carries(2)), "The laden Force takes only what its own hold still allows.");
        }
    }

    [Test, Description("A resource too heavy for the room a Force has left is left where it lies, rather than a part unit of it being carried off.")]
    public void ShouldGiveNothingWhenOneUnitOutweighsTheRoom()
    {
        // Room for ten units of a foodstuff, against a resource yielding one log per unit.
        IReadOnlyList<TakeResourcesShare> shares = TakeResourcesRules.PlanShares([Taker(1, 10)], Carries(100), _LOG_WEIGHT);

        Assert.That(shares[0].UnitsTakenRaw, Is.Zero);
    }

    [Test, Description("Forces are served in ascending id whatever order the client listed them, so the same order against the same patch always divides it the same way.")]
    public void ShouldServeForcesInAscendingIdWhateverOrderTheyArrive()
    {
        // A patch holding one and a half Forces' worth, against two Forces with equal room.
        long available = Carries(2) + (Carries(2) / 2);

        IReadOnlyList<TakeResourcesShare> shares = PlanShares([Taker(9, 2), Taker(4, 2)], available);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(shares.Select(share => share.Taker.UnitInstanceId), Is.EqualTo(new[] { 4, 9 }).AsCollection);
            Assert.That(shares[0].UnitsTakenRaw, Is.EqualTo(Carries(2)), "The lower id loads up first.");
            Assert.That(shares[1].UnitsTakenRaw, Is.EqualTo(available - Carries(2)), "The second gets only the remainder.");
        }
    }

    [Test, Description("A Force that arrives at an emptied patch is still reported, carrying a zero, because the player has to be told who came away empty-handed.")]
    public void ShouldReportAForceThatGetsNothing()
    {
        IReadOnlyList<TakeResourcesShare> shares = PlanShares([Taker(1, 1), Taker(2, 1)], Carries(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(shares, Has.Exactly(2).Items);
            Assert.That(shares[0].UnitsTakenRaw, Is.EqualTo(Carries(1)));
            Assert.That(shares[1].UnitsTakenRaw, Is.Zero);
        }
    }

    [Test, Description("A patch already at nothing hands out nothing rather than a negative share, which would credit cargo and grow the patch.")]
    public void ShouldGiveNothingFromAnEmptyPatch()
    {
        IReadOnlyList<TakeResourcesShare> shares = PlanShares([Taker(1, 10)], 0);

        Assert.That(shares[0].UnitsTakenRaw, Is.Zero);
    }

    [Test, Description("The shares must sum to no more than the patch held, since their total is what comes off the instance's quantity in one write.")]
    public void ShouldNeverPlanMoreThanThePatchHolds()
    {
        // A patch holding one and a quarter Forces' worth, against three Forces with room for more than it holds between them.
        long available = Carries(2) + (Carries(2) / 4);

        IReadOnlyList<TakeResourcesShare> shares = PlanShares([Taker(1, 2), Taker(2, 2), Taker(3, 2)], available);

        Assert.That(shares.Sum(share => share.UnitsTakenRaw), Is.EqualTo(available));
    }

    #endregion
}
