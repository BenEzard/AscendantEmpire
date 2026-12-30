using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// How a Settlement works the MapResource patches on its territory.
/// </summary>
internal enum PatchTakeMode
{
    /// <summary>
    /// The early game: the regrowth plus a share of what the patch held when first worked, so it runs down over several Rounds and exhausts.
    /// </summary>
    Strip = 1,

    /// <summary>
    /// Managed land: the regrowth only, so the patch holds steady.
    /// </summary>
    Sustainable = 2
}

/// <summary>
/// How much of one MapResource patch a Settlement takes off one of its territory tiles in a Round, and how a Distribution's take splits into its Assets.
/// </summary>
/// <remarks>
/// <para>
/// Strip takes <c>regrowth + stripRate × firstWorkedQuantity</c>, sustainable takes the regrowth alone, and either is scaled by the tile's staffed fraction and
/// capped at what the patch holds. The regrowth is what the patch would grow at its current quantity, counted even at its ceiling where regeneration grows nothing,
/// so a full patch is not penalised. See "MapResources on the territory" in <c>docs/design/settlements.md</c>.
/// </para>
/// <para>
/// Every figure is raw fixed-point: quantities by <see cref="ScaledAmount.Scale"/>, the strip rate by <see cref="ScaledPercent.Scale"/>.
/// </para>
/// </remarks>
internal static class SettlementPatchHarvestCalculator
{
    /// <param name="quantityRaw">What the patch holds; a Distribution's total.</param>
    /// <param name="firstWorkedQuantityRaw">What the patch held when a Settlement first worked it, which the strip rate is a share of.</param>
    /// <param name="growthPercentage">The habitat's growth, as a fraction.</param>
    /// <param name="workers">The workers on the tile, from <see cref="SettlementWorkAllocation"/>.</param>
    /// <param name="requirement">The workers needed to work the tile fully, at least 1.</param>
    /// <returns>Units of the patch to take, never negative and never more than it holds.</returns>
    public static long CalculateTakeRaw(
        long quantityRaw,
        long firstWorkedQuantityRaw,
        decimal growthPercentage,
        ScaledPercent stripRate,
        long workers,
        int requirement,
        PatchTakeMode mode)
    {
        if (quantityRaw <= 0 || workers <= 0)
        {
            return 0;
        }

        Int128 take = MapResourceRegenerationRules.GrowthAmount(quantityRaw, growthPercentage);

        if (mode == PatchTakeMode.Strip && stripRate.RawValue > 0)
        {
            take += (Int128)firstWorkedQuantityRaw * stripRate.RawValue / ScaledPercent.Scale;
        }

        if (workers < requirement)
        {
            take = take * workers / requirement;
        }

        return take >= quantityRaw ? quantityRaw : (long)take;
    }

    /// <summary>
    /// Shares a take across a Distribution's Assets in proportion to their current amounts, each share floored to whole units unless the take clears the patch.
    /// </summary>
    /// <remarks>
    /// <para>
    /// What the floors drop stays on the tile rather than being handed out, so a rare Asset is only taken once its share reaches a whole unit. See "Extraction" under
    /// Distribution in <c>docs/design/campaign-map/map-resources.md</c>.
    /// </para>
    /// <para>
    /// A take of everything the patch holds includes the fractions, since a patch left with any would regrow and never go dormant.
    /// </para>
    /// </remarks>
    /// <returns>The raw amount taken of each Asset that gives any, which the instance is charged in full.</returns>
    public static IReadOnlyDictionary<int, long> SplitDistributionTake(IReadOnlyCollection<DistributedQuantity> amounts, long takeRaw)
    {
        ArgumentNullException.ThrowIfNull(amounts);

        long total = amounts.Sum(amount => Math.Max(0, amount.Amount));

        if (total <= 0 || takeRaw <= 0)
        {
            return new Dictionary<int, long>();
        }

        if (takeRaw >= total)
        {
            return amounts.Where(amount => amount.Amount > 0).ToDictionary(amount => amount.AssetId, amount => amount.Amount);
        }

        var takenByAssetId = new Dictionary<int, long>();

        foreach (DistributedQuantity amount in amounts.Where(amount => amount.Amount > 0))
        {
            long share = (long)((Int128)takeRaw * amount.Amount / total);
            long taken = Math.Min(amount.Amount, ScaledAmount.FromRaw(share).FloorToWhole().RawValue);

            if (taken > 0)
            {
                takenByAssetId[amount.AssetId] = taken;
            }
        }

        return takenByAssetId;
    }
}
