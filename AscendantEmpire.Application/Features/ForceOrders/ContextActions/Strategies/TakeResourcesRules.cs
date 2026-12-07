using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

/// <summary>
/// How much of a MapResource a Force takes when it loads up, and what it costs them.
/// </summary>
/// <remarks>
/// <para>
/// Pure static, read by <see cref="TakeResourcesStrategy"/> for the button, by the options endpoint for what the dialog promises, and by the handler for
/// what it actually writes. One place, so the three cannot disagree about what a Force would get.
/// </para>
/// <para>
/// <b>A take is bounded by what the Force can still carry.</b> A MapResource is charged in units of the resource while a Carrying Capacity is a weight of
/// Assets, so the bound is computed in weight and converted back through the yields' own rates - see <c>docs/design/asset-banks.md</c>, "Force cargo".
/// </para>
/// </remarks>
internal static class TakeResourcesRules
{
    /// <summary>
    /// What one whole unit of a MapResource weighs once it is cargo, as a raw fixed-point weight.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Summed across the yields the Player actually receives, since a yield their switches leave off is never credited and so costs them nothing to carry.
    /// Zero means weightless rather than uncarryable: a yield of an Asset that cannot be carried at all never reaches a takeable resource.
    /// </para>
    /// <para>
    /// Summed at full precision and rounded up, rather than through <c>ForceCarryingCapacityCalculator.CalculateWeightRaw</c>, which truncates. A rate and a
    /// weight that multiply out below 0.001 would otherwise floor to nothing, read as weightless, and win a Force the whole patch - which
    /// <c>AssetBankCargoService</c> then weighs for itself and refuses whole, failing the order. Rounding up holds this bound at or above what the credit
    /// will actually weigh, so a share granted here always fits.
    /// </para>
    /// </remarks>
    public static long CalculateWeightPerResourceUnitRaw(IEnumerable<TakeableMapResourceYield> yields)
    {
        ArgumentNullException.ThrowIfNull(yields);

        Int128 productSum = yields.Aggregate(
            Int128.Zero,
            (total, yield) => total + (Int128)Math.Max(0, yield.AmountPerUnit) * Math.Max(0, yield.CarryingWeight));

        Int128 weightRaw = (productSum + ScaledAmount.Scale - 1) / ScaledAmount.Scale;

        return weightRaw > long.MaxValue ? long.MaxValue : (long)weightRaw;
    }

    /// <summary>
    /// How much of a MapResource a Force could carry away, as a raw fixed-point quantity.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Floored to whole units.</b> The handler charges the instance in raw and reports <c>ToWholeRoundedDown()</c>, so an unfloored share would have a
    /// Force take 3.7 units, be told it took 3, and bank 3.7 units' worth of Assets.
    /// </para>
    /// <para>
    /// A resource that costs nothing to carry is bounded only by the patch, which the caller clamps against - so a full hold is no bar to taking it, and the
    /// free figure is never consulted. Widened for the multiply, since a budget times the scale passes a <see cref="long"/> well inside legitimate figures.
    /// </para>
    /// <para>
    /// The whole budget is read first because two different states both show nothing free: a hold filled to its budget, and a Force the capacity read could
    /// not price at all. Only the first may take a weightless resource; the second can carry nothing of anything, and handing it an unbounded share would let
    /// a Force with no compiled snapshot strip a patch.
    /// </para>
    /// </remarks>
    /// <param name="capacityRaw">The Force's whole budget, raw. Nothing or less means it was never priced and can carry nothing.</param>
    /// <param name="freeCapacityRaw">What the Force can still carry, raw. Nothing or less carries nothing that has a weight.</param>
    /// <param name="weightPerResourceUnitRaw">From <see cref="CalculateWeightPerResourceUnitRaw"/>.</param>
    public static long CalculateUnitsAffordableRaw(long capacityRaw, long freeCapacityRaw, long weightPerResourceUnitRaw)
    {
        if (capacityRaw <= 0)
        {
            return 0;
        }

        if (weightPerResourceUnitRaw <= 0)
        {
            return long.MaxValue;
        }

        if (freeCapacityRaw <= 0)
        {
            return 0;
        }

        Int128 affordableRaw = (Int128)freeCapacityRaw * ScaledAmount.Scale / weightPerResourceUnitRaw;
        Int128 wholeUnitsRaw = affordableRaw - (affordableRaw % ScaledAmount.Scale);

        return wholeUnitsRaw > long.MaxValue ? long.MaxValue : (long)wholeUnitsRaw;
    }

    /// <summary>
    /// How much of an Asset a quantity of a MapResource gives, at a yield's rate.
    /// </summary>
    /// <remarks>
    /// Both figures are raw fixed-point, so the scale has to come back out of their product - the same arithmetic <c>TileFoodStockReader</c> does when it
    /// prices a patch as food. Widened to <see cref="Int128"/> for the multiply, which overflows a <see cref="long"/> well inside legitimate quantities.
    /// </remarks>
    public static long CalculateAssetAmountRaw(long unitsTakenRaw, long amountPerUnit)
    {
        if (unitsTakenRaw <= 0 || amountPerUnit <= 0)
        {
            return 0;
        }

        return (long)((Int128)unitsTakenRaw * amountPerUnit / ScaledAmount.Scale);
    }

    /// <summary>
    /// How a selection of Forces divides one MapResource between them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>First come, first served, in ascending Force id.</b> Each Force takes everything it can carry before the next is offered what is left, so a large
    /// selection on a small patch leaves the later Forces with nothing. Not levelled, unlike a bank credit: levelling is for spreading one quantity fairly
    /// across stores the same Player owns, and this is several Forces racing for a patch. Ascending id rather than the order the client listed them, so the
    /// same order against the same patch always produces the same shares.
    /// </para>
    /// <para>
    /// A Force allotted nothing is still in the result, carrying a zero, because the player has to be told who came away empty-handed - whether the patch
    /// ran out before its turn or its own hold was already full.
    /// </para>
    /// </remarks>
    /// <param name="takers">The Forces in the order, in any order.</param>
    /// <param name="availableRaw">What the MapResource holds, raw fixed-point.</param>
    /// <param name="weightPerResourceUnitRaw">From <see cref="CalculateWeightPerResourceUnitRaw"/>.</param>
    public static IReadOnlyList<TakeResourcesShare> PlanShares(
        IReadOnlyCollection<TakeResourcesTaker> takers,
        long availableRaw,
        long weightPerResourceUnitRaw)
    {
        ArgumentNullException.ThrowIfNull(takers);

        long remaining = Math.Max(0, availableRaw);
        List<TakeResourcesShare> shares = [];

        foreach (TakeResourcesTaker taker in takers.OrderBy(taker => taker.UnitInstanceId))
        {
            // The clamp against the patch stays raw, since that fraction is the tile's own remainder rather than one this calculation invented.
            long share = Math.Min(remaining, CalculateUnitsAffordableRaw(taker.CapacityRaw, taker.FreeCapacityRaw, weightPerResourceUnitRaw));

            shares.Add(new TakeResourcesShare(taker, share));
            remaining -= share;
        }

        return shares;
    }
}

/// <summary>
/// One Force offered a share of a MapResource: who it is, how much weight it can carry in all, and how much of that is still free.
/// </summary>
/// <remarks>
/// Flat and free of EF, so the same arithmetic serves the strategy's context, the options endpoint's promise and the handler's write without any of the
/// three needing the others' view of a Force. Both figures already count what the Player's technologies grant, and the free one what the Force is carrying.
/// The budget is carried alongside the remainder because a Force that was never priced and one whose hold is full both show nothing free.
/// </remarks>
internal sealed record TakeResourcesTaker(int UnitInstanceId, string DisplayName, long CapacityRaw, long FreeCapacityRaw);

/// <summary>
/// What one Force in a take comes away with, raw fixed-point.
/// </summary>
internal sealed record TakeResourcesShare(TakeResourcesTaker Taker, long UnitsTakenRaw);
