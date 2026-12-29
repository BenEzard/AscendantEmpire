using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Maps.Depletion.Services;

/// <summary>
/// Converts between the units a MapResource patch is counted in and the amount of an Asset a Force eats from it.
/// </summary>
/// <remarks>
/// Every figure is raw fixed-point, so the scale has to come back out of each product. Both directions round down.
/// </remarks>
internal static class PatchFoodQuantity
{
    /// <summary>
    /// How much of the Asset a patch's units amount to.
    /// </summary>
    public static ScaledAmount ToAssetAmount(long unitsRaw, long amountPerUnit)
    {
        return ScaledAmount.FromRaw((long)((Int128)unitsRaw * amountPerUnit / ScaledAmount.Scale));
    }

    /// <summary>
    /// What a patch holds once an amount of one of its Assets has been eaten from it, never below 0.
    /// </summary>
    /// <param name="amountPerUnit">The yield rate the Asset was priced at, above 0.</param>
    public static long LowerBy(long unitsRaw, ScaledAmount eaten, long amountPerUnit)
    {
        long unitsEaten = (long)((Int128)eaten.RawValue * ScaledAmount.Scale / amountPerUnit);

        return Math.Max(0, unitsRaw - unitsEaten);
    }
}
