using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// How much of one resource a Settlement takes off one of its territory tiles in a Round.
/// </summary>
/// <remarks>
/// Territory is managed land, which gives its full yield every Round and never depletes, so food and materials take the same arithmetic: the owner's yield times
/// the staffed fraction, <c>MIN(1, workers ÷ requirement)</c>. One crew works the whole tile, so every resource it offers takes the same fraction. See "Labour" in
/// <c>docs/design/settlements.md</c>.
/// </remarks>
internal static class SettlementHarvestCalculator
{
    /// <param name="yieldValue">The owner's yield on the tile, river included for food, or <see langword="null"/> where the biome does not have the resource.</param>
    /// <param name="workers">The workers on the tile, from <see cref="SettlementWorkAllocation"/>.</param>
    /// <param name="requirement">The workers needed to work the tile fully, at least 1.</param>
    /// <returns>The amount to take, which is never negative.</returns>
    public static ScaledAmount CalculateTake(ScaledAmount? yieldValue, long workers, int requirement)
    {
        if (yieldValue is null || yieldValue.Value <= ScaledAmount.Zero || workers <= 0)
        {
            return ScaledAmount.Zero;
        }

        if (workers >= requirement)
        {
            return yieldValue.Value;
        }

        return yieldValue.Value.Multiply(workers).Divide(requirement);
    }
}
