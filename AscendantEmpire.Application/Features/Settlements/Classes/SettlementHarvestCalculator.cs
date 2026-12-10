using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// How much of one resource a Settlement takes off one of its territory tiles in a Round.
/// </summary>
/// <remarks>
/// Territory is managed land, which gives its full yield every Round and never depletes, so food and materials take the same arithmetic:
/// <c>MIN(owner's yield, civilians × CIVILIAN_HARVEST_RATE)</c>. See "Harvest" in <c>docs/design/settlements.md</c>.
/// </remarks>
internal static class SettlementHarvestCalculator
{
    /// <summary>
    /// Whole units of one resource one civilian takes from one tile in a Round.
    /// </summary>
    /// <remarks>
    /// Binds only on a small Settlement while every civilian works every tile; it becomes the real constraint once civilians are allocated to tiles - see
    /// <see cref="SettlementWorkAllocation"/>.
    /// </remarks>
    public const int CIVILIAN_HARVEST_RATE = 1;

    /// <summary>
    /// What a Settlement takes of one resource: <c>MIN(owner's yield, civilians × CIVILIAN_HARVEST_RATE)</c>.
    /// </summary>
    /// <param name="yieldValue">The owner's yield on the tile, river included for food, or <see langword="null"/> where the biome does not have the resource.</param>
    /// <param name="civilians">The civilians working the tile, from <see cref="SettlementWorkAllocation.CiviliansOnTile"/>.</param>
    /// <returns>The amount to take, which is never negative.</returns>
    public static ScaledAmount CalculateTake(ScaledAmount? yieldValue, long civilians)
    {
        if (yieldValue is null || civilians <= 0)
        {
            return ScaledAmount.Zero;
        }

        ScaledAmount staffedShare = ScaledAmount.FromWhole(civilians * CIVILIAN_HARVEST_RATE);
        ScaledAmount take = yieldValue.Value < staffedShare ? yieldValue.Value : staffedShare;

        return take < ScaledAmount.Zero ? ScaledAmount.Zero : take;
    }
}
