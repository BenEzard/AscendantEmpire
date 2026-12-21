using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Maps.Biomes.Services;

/// <summary>
/// The one formula that turns a biome's base labour requirement and a Player's summed labour modifiers into the workers that Player needs to fully work a tile.
/// </summary>
/// <remarks>
/// <c>Base + Base × ΣPercent + ΣFlat</c>, the same shape as <see cref="YieldValueCalculator"/>. A part-worker rounds up, since a tile is not fully worked until
/// someone covers that part too, and the result is floored at <see cref="MINIMUM_REQUIREMENT"/> so no stack of modifiers makes a tile free to work.
/// </remarks>
internal static class LabourRequirementCalculator
{
    /// <summary>
    /// The fewest workers any tile can need.
    /// </summary>
    public const int MINIMUM_REQUIREMENT = 1;

    /// <param name="baseRequirement">The biome's <c>LabourRequirement</c>.</param>
    /// <param name="flatTotal">The sum of every applicable modifier's flat part, in workers. Negative lowers the requirement.</param>
    /// <param name="percentTotal">The sum of every applicable modifier's percentage part, applied to the base only. Negative lowers the requirement.</param>
    public static int CalculateRequirement(int baseRequirement, ScaledAmount flatTotal, ScaledPercent percentTotal)
    {
        ScaledAmount requirement = ScaledAmount.FromWhole(baseRequirement).AddBonus(percentTotal) + flatTotal;

        long wholeWorkers = requirement.ToWholeRoundedUp();

        return wholeWorkers < MINIMUM_REQUIREMENT ? MINIMUM_REQUIREMENT : (int)Math.Min(wholeWorkers, int.MaxValue);
    }
}
