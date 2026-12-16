using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

/// <summary>
/// How much of an Asset a MapResource holds, what taking some of it costs the instance, and who goes short when a tile cannot meet a plan.
/// </summary>
/// <remarks>
/// <para>
/// Pure static, read by the options endpoint for what the dialog is offered and by the handler for what it actually writes. One place, so the promise and
/// the outcome cannot disagree.
/// </para>
/// <para>
/// <b>An Asset is taken on its own.</b> A MapResource yields several Assets at once at its type's rates, but the dialog moves Assets rather than patches, so
/// each Asset is charged against the instance by itself - taking the berries lowers what is left of everything else that patch would have given, and the
/// yields the player did not ask for are simply not extracted. That is the same waste their own yield switches already allow.
/// </para>
/// </remarks>
internal static class TakeResourcesRules
{
    /// <summary>
    /// How much of an Asset a quantity of a MapResource holds, at a yield's rate.
    /// </summary>
    /// <remarks>
    /// Both figures are raw fixed-point, so the scale has to come back out of their product - the same arithmetic <c>TileFoodStockReader</c> does when it
    /// prices a patch as food. Widened to <see cref="Int128"/> for the multiply, which overflows a <see cref="long"/> well inside legitimate quantities.
    /// </remarks>
    public static long CalculateAssetAmountRaw(long unitsRaw, long amountPerUnit)
    {
        if (unitsRaw <= 0 || amountPerUnit <= 0)
        {
            return 0;
        }

        return (long)((Int128)unitsRaw * amountPerUnit / ScaledAmount.Scale);
    }

    /// <summary>
    /// What a quantity of an Asset costs the instance it came off, in units of the MapResource.
    /// </summary>
    /// <remarks>
    /// <b>Rounded up.</b> A rate that does not divide the amount leaves a fraction of a unit, and charging the instance for the whole of it is the only
    /// direction that cannot credit a Force with more than the patch paid for. The loss is at most a thousandth of a unit per draw.
    /// </remarks>
    public static long CalculateUnitsForAssetRaw(long assetAmountRaw, long amountPerUnit)
    {
        if (assetAmountRaw <= 0 || amountPerUnit <= 0)
        {
            return 0;
        }

        Int128 unitsRaw = (((Int128)assetAmountRaw * ScaledAmount.Scale) + amountPerUnit - 1) / amountPerUnit;

        return unitsRaw > long.MaxValue ? long.MaxValue : (long)unitsRaw;
    }

    /// <summary>
    /// Divides what the tile actually holds between the Forces that asked for it, and says what that cost each instance.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>First come, first served, in ascending Force id.</b> Each Force's request is met in full before the next is offered what is left, so a plan built
    /// against a flattering estimate leaves the later Forces short. Not levelled, unlike a bank credit: levelling is for spreading one quantity fairly across
    /// stores the same Player owns, and this is several Forces drawing on one patch. Ascending id rather than the order the client listed them, so the same
    /// plan against the same patch always produces the same shares.
    /// </para>
    /// <para>
    /// Each Asset is drawn from the instances holding it in tile slot order, so a tile with two patches of the same thing empties the first one first rather
    /// than halving both.
    /// </para>
    /// <para>
    /// A demand met with nothing is still in the result, carrying its whole shortfall, because the player has to be told who came away empty-handed.
    /// </para>
    /// </remarks>
    /// <param name="supplies">What is on the tile, in any order.</param>
    /// <param name="demands">What each Force wants off the tile, in any order. One per Force and Asset.</param>
    public static TakeResourcesAllocation Allocate(
        IReadOnlyCollection<TakeResourcesSupply> supplies,
        IReadOnlyCollection<TakeResourcesDemand> demands)
    {
        ArgumentNullException.ThrowIfNull(supplies);
        ArgumentNullException.ThrowIfNull(demands);

        Dictionary<int, long> remainingByInstanceId = supplies.ToDictionary(
            supply => supply.MapResourceInstanceId,
            supply => Math.Max(0, supply.QuantityRaw));

        TakeResourcesSupply[] inDrawOrder = [.. supplies.OrderBy(supply => supply.Slot).ThenBy(supply => supply.MapResourceInstanceId)];
        List<TakeResourcesGrant> grants = [];

        foreach (TakeResourcesDemand demand in demands.OrderBy(demand => demand.AssetId).ThenBy(demand => demand.UnitInstanceId))
        {
            long wanted = Math.Max(0, demand.AmountRaw);
            long granted = 0;

            foreach (TakeResourcesSupply supply in inDrawOrder)
            {
                if (wanted <= 0)
                {
                    break;
                }

                if (!supply.AmountPerUnitByAssetId.TryGetValue(demand.AssetId, out long amountPerUnit) || amountPerUnit <= 0)
                {
                    continue;
                }

                long remainingUnitsRaw = remainingByInstanceId[supply.MapResourceInstanceId];

                // Whole units only: a part unit is not something a Force can carry, and the handler reports what it granted as whole units anyway.
                long drawRaw = ScaledAmount
                    .FromRaw(Math.Min(wanted, CalculateAssetAmountRaw(remainingUnitsRaw, amountPerUnit)))
                    .FloorToWhole()
                    .RawValue;

                if (drawRaw <= 0)
                {
                    continue;
                }

                // Clamped against the remainder as well as derived from it, since rounding the cost up could otherwise charge a hair more than is there.
                remainingByInstanceId[supply.MapResourceInstanceId] =
                    remainingUnitsRaw - Math.Min(remainingUnitsRaw, CalculateUnitsForAssetRaw(drawRaw, amountPerUnit));

                granted += drawRaw;
                wanted -= drawRaw;
            }

            grants.Add(new TakeResourcesGrant(demand.UnitInstanceId, demand.AssetId, granted, Math.Max(0, demand.AmountRaw) - granted));
        }

        TakeResourcesCharge[] charges =
        [
            .. inDrawOrder
                .Select(supply => new TakeResourcesCharge(
                    supply.MapResourceInstanceId,
                    Math.Max(0, supply.QuantityRaw) - remainingByInstanceId[supply.MapResourceInstanceId]))
                .Where(charge => charge.UnitsRaw > 0)
        ];

        return new TakeResourcesAllocation(grants, charges);
    }

    /// <summary>
    /// Meets what the Forces want off the tile from its dropped piles, and passes on what the piles could not.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Run before <see cref="Allocate"/>, so a pile is drawn down before any MapResource: a pile is goods already gathered, and it expires where a patch does not.
    /// The same order as there - Asset, then ascending Force id - so the same plan always settles the same way.
    /// </para>
    /// <para>
    /// No shortfall is reported here. What a pile cannot meet is in <see cref="TakeResourcesPileAllocation.Remaining"/>, and the patches report it if they cannot
    /// meet it either.
    /// </para>
    /// </remarks>
    /// <param name="pileRawByAssetId">What lies loose on the tile, per Asset. Whole units, as a pile always is.</param>
    public static TakeResourcesPileAllocation AllocateFromPiles(
        IReadOnlyDictionary<int, long> pileRawByAssetId,
        IReadOnlyCollection<TakeResourcesDemand> demands)
    {
        ArgumentNullException.ThrowIfNull(pileRawByAssetId);
        ArgumentNullException.ThrowIfNull(demands);

        Dictionary<int, long> leftByAssetId = pileRawByAssetId.ToDictionary(entry => entry.Key, entry => Math.Max(0, entry.Value));
        List<TakeResourcesGrant> grants = [];
        List<TakeResourcesDemand> remaining = [];
        var takenByAssetId = new Dictionary<int, long>();

        foreach (TakeResourcesDemand demand in demands.OrderBy(demand => demand.AssetId).ThenBy(demand => demand.UnitInstanceId))
        {
            long wanted = Math.Max(0, demand.AmountRaw);
            long left = leftByAssetId.GetValueOrDefault(demand.AssetId);
            long grantedRaw = ScaledAmount.FromRaw(Math.Min(wanted, left)).FloorToWhole().RawValue;

            if (grantedRaw > 0)
            {
                leftByAssetId[demand.AssetId] = left - grantedRaw;
                takenByAssetId[demand.AssetId] = takenByAssetId.GetValueOrDefault(demand.AssetId) + grantedRaw;
                grants.Add(new TakeResourcesGrant(demand.UnitInstanceId, demand.AssetId, grantedRaw, 0));
            }

            if (wanted - grantedRaw > 0)
            {
                remaining.Add(demand with { AmountRaw = wanted - grantedRaw });
            }
        }

        return new TakeResourcesPileAllocation(grants, takenByAssetId, remaining);
    }
}

/// <summary>
/// One MapResource a plan can draw on: what it holds, and what a unit of it gives of each Asset.
/// </summary>
/// <remarks>Flat and free of EF, so the allocation is pure and testable without a database behind it.</remarks>
/// <param name="QuantityRaw">What the instance holds, raw fixed-point.</param>
/// <param name="AmountPerUnitByAssetId">The type's rate per Asset, already filtered to the yields this Player receives.</param>
internal sealed record TakeResourcesSupply(
    int MapResourceInstanceId,
    byte Slot,
    long QuantityRaw,
    IReadOnlyDictionary<int, long> AmountPerUnitByAssetId);

/// <summary>What one Force wants off the tile, raw fixed-point.</summary>
internal sealed record TakeResourcesDemand(int UnitInstanceId, int AssetId, long AmountRaw);

/// <summary>What one Force actually gets off the tile, and what it asked for and did not, both raw fixed-point.</summary>
internal sealed record TakeResourcesGrant(int UnitInstanceId, int AssetId, long GrantedRaw, long ShortfallRaw);

/// <summary>What one MapResource instance is charged, in units of itself, raw fixed-point.</summary>
internal sealed record TakeResourcesCharge(int MapResourceInstanceId, long UnitsRaw);

/// <summary>What the tile's piles gave each Force, what that took off each pile, and the demands still to be met from the patches, all raw fixed-point.</summary>
internal sealed record TakeResourcesPileAllocation(
    IReadOnlyList<TakeResourcesGrant> Grants,
    IReadOnlyDictionary<int, long> TakenRawByAssetId,
    IReadOnlyList<TakeResourcesDemand> Remaining);

/// <summary>The whole division: what every Force gets, and what every instance pays for it.</summary>
internal sealed record TakeResourcesAllocation(
    IReadOnlyList<TakeResourcesGrant> Grants,
    IReadOnlyList<TakeResourcesCharge> Charges);
