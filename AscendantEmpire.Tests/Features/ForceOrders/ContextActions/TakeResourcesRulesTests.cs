using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Tests.Features.ForceOrders.ContextActions;

/// <summary>
/// Pure unit tests for <see cref="TakeResourcesRules"/> — the arithmetic behind what a patch holds, what taking it costs, and who goes short.
/// </summary>
/// <remarks>
/// These are the numbers the dialog is offered and the numbers the write produces, so an error here would be an error the player sees twice: once as an
/// offer and once as a different outcome.
/// </remarks>
[TestFixture]
internal class TakeResourcesRulesTests
{
    private const int _BERRIES_ASSET_ID = 7;
    private const int _HIDES_ASSET_ID = 8;

    /// <summary>1.0 of the Asset per unit of the resource, so the Asset reads as the units themselves.</summary>
    private const long _ONE_PER_UNIT = 1_000;

    [Test, Description("A yield's rate is itself fixed-point, so the scale has to come back out of the product or every patch would read a thousandfold.")]
    public void ShouldPriceAQuantityAtTheYieldsRate()
    {
        // 10 whole units, at 2.5 of the Asset per unit.
        long amount = TakeResourcesRules.CalculateAssetAmountRaw(ScaledAmount.FromWhole(10).RawValue, (long)(2.5 * ScaledAmount.Scale));

        Assert.That(amount, Is.EqualTo(ScaledAmount.FromWhole(25).RawValue));
    }

    [Test, Description("An empty patch, or a yield rated at nothing, must price at nothing rather than a rounding artefact.")]
    [TestCase(0L, 1_000L, Description = "An empty patch.")]
    [TestCase(1_000L, 0L, Description = "A yield that gives nothing.")]
    [TestCase(-1_000L, 1_000L, Description = "Bad data, which must not invert into a credit.")]
    public void ShouldPriceNothingWhenEitherFigureIsNotPositive(long unitsRaw, long amountPerUnit)
    {
        Assert.That(TakeResourcesRules.CalculateAssetAmountRaw(unitsRaw, amountPerUnit), Is.Zero);
    }

    [Test, Description("The multiply is widened to Int128 precisely so a legitimate quantity at a legitimate rate cannot wrap into a negative balance.")]
    public void ShouldPriceALargeQuantityWithoutOverflowing()
    {
        // A million whole units at 1,000 per unit: the unwidened product passes long.MaxValue by three orders of magnitude.
        long amount = TakeResourcesRules.CalculateAssetAmountRaw(1_000_000L * ScaledAmount.Scale, 1_000L * ScaledAmount.Scale);

        Assert.That(amount, Is.EqualTo(1_000_000_000L * ScaledAmount.Scale));
    }

    [Test, Description("Taking an Asset is charged against the instance, so the cost is the amount divided by the rate that produced it.")]
    public void ShouldChargeTheInstanceAtTheYieldsRate()
    {
        // Ten of the Asset from a yield giving two per unit costs five units.
        long units = TakeResourcesRules.CalculateUnitsForAssetRaw(ScaledAmount.FromWhole(10).RawValue, 2 * _ONE_PER_UNIT);

        Assert.That(units, Is.EqualTo(ScaledAmount.FromWhole(5).RawValue));
    }

    [Test, Description("A rate that does not divide the amount leaves a fraction of a unit, and the instance pays the whole of it - the only direction that cannot credit more than the patch bought.")]
    public void ShouldRoundTheInstancesCostUp()
    {
        // One of the Asset from a yield giving three per unit is a third of a unit, which raw cannot hold exactly.
        long units = TakeResourcesRules.CalculateUnitsForAssetRaw(ScaledAmount.FromWhole(1).RawValue, 3 * _ONE_PER_UNIT);

        Assert.That(units, Is.EqualTo(334), "0.334 of a unit rather than 0.333, so the credit is covered.");
    }

    [Test, Description("Nothing taken, or a yield rated at nothing, must cost the instance nothing rather than divide by it.")]
    [TestCase(0L, 1_000L, Description = "Nothing taken.")]
    [TestCase(1_000L, 0L, Description = "A yield that gives nothing.")]
    public void ShouldChargeNothingWhenEitherFigureIsNotPositive(long assetAmountRaw, long amountPerUnit)
    {
        Assert.That(TakeResourcesRules.CalculateUnitsForAssetRaw(assetAmountRaw, amountPerUnit), Is.Zero);
    }

    [Test, Description("The ordinary case: one Force asking for less than the patch holds is met in full, and the patch is charged what that amount cost.")]
    public void ShouldMeetADemandThePatchCanCover()
    {
        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate(
            [Patch(instanceId: 41, slot: 1, quantityWhole: 100)],
            [Demand(forceId: 4, wholeUnits: 30)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Grants.Single().GrantedRaw, Is.EqualTo(Whole(30)));
            Assert.That(allocation.Grants.Single().ShortfallRaw, Is.Zero);
            Assert.That(allocation.Charges.Single().UnitsRaw, Is.EqualTo(Whole(30)), "One Asset per unit, so thirty Assets cost thirty units.");
        }
    }

    [Test, Description("The player drags against their own estimate of a patch, so a demand past what is really there is met with what is and reports the rest short.")]
    public void ShouldReportAShortfallWhereThePatchHasLess()
    {
        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate(
            [Patch(instanceId: 41, slot: 1, quantityWhole: 20)],
            [Demand(forceId: 4, wholeUnits: 30)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Grants.Single().GrantedRaw, Is.EqualTo(Whole(20)));
            Assert.That(allocation.Grants.Single().ShortfallRaw, Is.EqualTo(Whole(10)));
        }
    }

    [Test, Description("First come, first served in ascending Force id, so the same plan against the same patch always divides it the same way.")]
    public void ShouldServeForcesInAscendingIdWhateverOrderTheyArrive()
    {
        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate(
            [Patch(instanceId: 41, slot: 1, quantityWhole: 30)],
            [Demand(forceId: 9, wholeUnits: 20), Demand(forceId: 4, wholeUnits: 20)]);

        TakeResourcesGrant first = allocation.Grants.Single(grant => grant.UnitInstanceId == 4);
        TakeResourcesGrant second = allocation.Grants.Single(grant => grant.UnitInstanceId == 9);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.GrantedRaw, Is.EqualTo(Whole(20)), "The lower id loads up first.");
            Assert.That(second.GrantedRaw, Is.EqualTo(Whole(10)), "The second gets only the remainder.");
            Assert.That(second.ShortfallRaw, Is.EqualTo(Whole(10)));
        }
    }

    [Test, Description("A Force that arrives at an emptied patch is still in the result, carrying its whole shortfall, because the player has to be told who came away empty-handed.")]
    public void ShouldReportAForceThatGetsNothing()
    {
        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate(
            [Patch(instanceId: 41, slot: 1, quantityWhole: 10)],
            [Demand(forceId: 4, wholeUnits: 10), Demand(forceId: 9, wholeUnits: 10)]);

        TakeResourcesGrant second = allocation.Grants.Single(grant => grant.UnitInstanceId == 9);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(second.GrantedRaw, Is.Zero);
            Assert.That(second.ShortfallRaw, Is.EqualTo(Whole(10)));
        }
    }

    [Test, Description("A whole-unit floor, since a part unit is not something a Force can carry and the outcome is reported in whole units anyway.")]
    public void ShouldGrantWholeUnitsOnly()
    {
        // A patch holding two and a half units of a resource giving one Asset each.
        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate(
            [Patch(instanceId: 41, slot: 1, quantityRaw: Whole(2) + (ScaledAmount.Scale / 2))],
            [Demand(forceId: 4, wholeUnits: 10)]);

        Assert.That(allocation.Grants.Single().GrantedRaw, Is.EqualTo(Whole(2)));
    }

    [Test, Description("Two patches of the same thing are one pile to the player, so a demand neither could meet alone is drawn from both in tile slot order.")]
    public void ShouldDrawFromSeveralPatchesInSlotOrder()
    {
        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate(
            [Patch(instanceId: 52, slot: 2, quantityWhole: 10), Patch(instanceId: 41, slot: 1, quantityWhole: 10)],
            [Demand(forceId: 4, wholeUnits: 15)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Grants.Single().GrantedRaw, Is.EqualTo(Whole(15)));
            Assert.That(allocation.Charges.Single(charge => charge.MapResourceInstanceId == 41).UnitsRaw, Is.EqualTo(Whole(10)), "Slot one is emptied first.");
            Assert.That(allocation.Charges.Single(charge => charge.MapResourceInstanceId == 52).UnitsRaw, Is.EqualTo(Whole(5)));
        }
    }

    [Test, Description("An Asset is charged against the instance on its own, so carrying off one of a patch's yields lowers what is left of the other.")]
    public void ShouldLowerASiblingYieldWhenOneIsTaken()
    {
        TakeResourcesSupply deer = new(
            41,
            1,
            Whole(10),
            new Dictionary<int, long> { [_BERRIES_ASSET_ID] = _ONE_PER_UNIT, [_HIDES_ASSET_ID] = _ONE_PER_UNIT });

        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate(
            [deer],
            [Demand(forceId: 4, wholeUnits: 10), Demand(forceId: 4, wholeUnits: 10, assetId: _HIDES_ASSET_ID)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Grants.Single(grant => grant.AssetId == _BERRIES_ASSET_ID).GrantedRaw, Is.EqualTo(Whole(10)));
            Assert.That(
                allocation.Grants.Single(grant => grant.AssetId == _HIDES_ASSET_ID).GrantedRaw,
                Is.Zero,
                "The first Asset emptied the patch, so the second has nothing left to come off.");
        }
    }

    [Test, Description("A patch that yields nothing the plan asked for is left alone, rather than charged for an Asset it could never have given.")]
    public void ShouldLeaveAPatchAloneWhenItYieldsNothingWanted()
    {
        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate(
            [Patch(instanceId: 41, slot: 1, quantityWhole: 100)],
            [Demand(forceId: 4, wholeUnits: 10, assetId: _HIDES_ASSET_ID)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Charges, Is.Empty);
            Assert.That(allocation.Grants.Single().ShortfallRaw, Is.EqualTo(Whole(10)));
        }
    }

    [Test, Description("A tile with nothing takeable on it grants nothing rather than failing, since the dialog may have been opened against a tile that changed under it.")]
    public void ShouldGrantNothingWithNoSupplies()
    {
        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate([], [Demand(forceId: 4, wholeUnits: 10)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Charges, Is.Empty);
            Assert.That(allocation.Grants.Single().ShortfallRaw, Is.EqualTo(Whole(10)));
        }
    }

    [Test, Description("Charges must never exceed what a patch held, since each one is subtracted straight off the instance's quantity.")]
    public void ShouldNeverChargeMoreThanAPatchHolds()
    {
        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate(
            [Patch(instanceId: 41, slot: 1, quantityWhole: 5)],
            [Demand(forceId: 1, wholeUnits: 10), Demand(forceId: 2, wholeUnits: 10), Demand(forceId: 3, wholeUnits: 10)]);

        Assert.That(allocation.Charges.Sum(charge => charge.UnitsRaw), Is.LessThanOrEqualTo(Whole(5)));
    }

    [Test, Description("A pile is divided first come, first served in ascending Force id, like a patch, and what it could not meet is left for the patches.")]
    public void ShouldMeetPileDemandsInAscendingForceIdOrder()
    {
        TakeResourcesPileAllocation allocation = TakeResourcesRules.AllocateFromPiles(
            new Dictionary<int, long> { [_BERRIES_ASSET_ID] = Whole(5) },
            [Demand(forceId: 7, wholeUnits: 4), Demand(forceId: 3, wholeUnits: 4)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Grants.Single(grant => grant.UnitInstanceId == 3).GrantedRaw, Is.EqualTo(Whole(4)));
            Assert.That(allocation.Grants.Single(grant => grant.UnitInstanceId == 7).GrantedRaw, Is.EqualTo(Whole(1)));
            Assert.That(allocation.TakenRawByAssetId[_BERRIES_ASSET_ID], Is.EqualTo(Whole(5)));
            Assert.That(allocation.Remaining.Single(), Is.EqualTo(Demand(forceId: 7, wholeUnits: 3)), "Only the unmet part goes on to the patches.");
        }
    }

    [Test, Description("A pile short of the demand gives all it has and passes the rest on, rather than refusing or overdrawing.")]
    public void ShouldGrantThePileAndLeaveTheRestWhenItFallsShort()
    {
        TakeResourcesPileAllocation allocation = TakeResourcesRules.AllocateFromPiles(
            new Dictionary<int, long> { [_BERRIES_ASSET_ID] = Whole(10) },
            [Demand(forceId: 4, wholeUnits: 11)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Grants.Single().GrantedRaw, Is.EqualTo(Whole(10)));
            Assert.That(allocation.TakenRawByAssetId[_BERRIES_ASSET_ID], Is.EqualTo(Whole(10)));
            Assert.That(allocation.Remaining.Single(), Is.EqualTo(Demand(forceId: 4, wholeUnits: 1)));
        }
    }

    [Test, Description("A demand for an Asset with no pile on the tile is passed on whole, so the patches still see it.")]
    public void ShouldPassOnDemandsWithNoPileUntouched()
    {
        TakeResourcesPileAllocation allocation = TakeResourcesRules.AllocateFromPiles(
            new Dictionary<int, long> { [_BERRIES_ASSET_ID] = Whole(10) },
            [Demand(forceId: 4, wholeUnits: 6, assetId: _HIDES_ASSET_ID)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allocation.Grants, Is.Empty);
            Assert.That(allocation.TakenRawByAssetId, Is.Empty);
            Assert.That(allocation.Remaining.Single(), Is.EqualTo(Demand(forceId: 4, wholeUnits: 6, assetId: _HIDES_ASSET_ID)));
        }
    }

    private static long Whole(int units)
    {
        return ScaledAmount.FromWhole(units).RawValue;
    }

    /// <summary>A patch of one Asset at one per unit, so the Asset on offer reads as the units themselves.</summary>
    private static TakeResourcesSupply Patch(int instanceId, byte slot, int quantityWhole = 0, long? quantityRaw = null)
    {
        return new TakeResourcesSupply(
            instanceId,
            slot,
            quantityRaw ?? Whole(quantityWhole),
            new Dictionary<int, long> { [_BERRIES_ASSET_ID] = _ONE_PER_UNIT });
    }

    private static TakeResourcesDemand Demand(int forceId, int wholeUnits, int assetId = _BERRIES_ASSET_ID)
    {
        return new TakeResourcesDemand(forceId, assetId, Whole(wholeUnits));
    }
}
