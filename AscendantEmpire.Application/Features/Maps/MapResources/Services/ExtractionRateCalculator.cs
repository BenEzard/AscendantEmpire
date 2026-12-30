using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.MapResources;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Services;

/// <summary>
/// The one formula that turns an extraction method's base strip rate and a Player's summed extraction modifiers into the share of what a patch held when first
/// worked that the Player's Settlements strip each Round.
/// </summary>
/// <remarks>
/// <c>Base + Base × ΣPercent + ΣFlat</c>, the same shape as <see cref="Biomes.Services.LabourRequirementCalculator"/>, floored at 0. See
/// <c>docs/superpowers/specs/2026-12-21-settlement-map-resource-harvest-design.md</c>.
/// </remarks>
internal static class ExtractionRateCalculator
{
    /// <summary>
    /// Each method a Settlement works, at its share of the first worked quantity stripped per Round with no modifiers. A method absent here is never worked by a
    /// Settlement.
    /// </summary>
    /// <remarks>
    /// Gathering is an early windfall, hunting and fishing last for the medium term, and a forest is a long-term feature of the land. Mine and Capture are absent: a
    /// seam needs a mine, and taking animals alive has rules of its own.
    /// </remarks>
    public static readonly IReadOnlyDictionary<ExtractionMethod, ScaledPercent> BASE_STRIP_RATES = new Dictionary<ExtractionMethod, ScaledPercent>
    {
        [ExtractionMethod.Gather] = ScaledPercent.FromWholePercent(12),
        [ExtractionMethod.Hunt] = ScaledPercent.FromPercent(4.5m),
        [ExtractionMethod.Fell] = ScaledPercent.FromWholePercent(2),
        [ExtractionMethod.Fish] = ScaledPercent.FromPercent(4.5m)
    };

    /// <param name="flatTotal">The sum of every applicable modifier's flat part, in percentage points.</param>
    /// <param name="percentTotal">The sum of every applicable modifier's percentage part, applied to the base only.</param>
    public static ScaledPercent CalculateStripRate(ScaledPercent baseRate, ScaledPercent flatTotal, ScaledPercent percentTotal)
    {
        long rate = checked(baseRate.RawValue + (baseRate.RawValue * percentTotal.RawValue / ScaledPercent.Scale) + flatTotal.RawValue);

        return ScaledPercent.FromRaw(Math.Max(0, rate));
    }
}
