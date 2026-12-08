using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <summary>
/// One Player's summed Carrying Capacity modifiers, ready to apply to whichever design figure a Force was built from.
/// </summary>
/// <remarks>
/// Applies itself through <see cref="ForceCarryingCapacityCalculator"/> rather than handing its totals out, the same shape
/// <see cref="PlayerExtractionEfficiencies"/> keeps: a caller holding the totals would be a second place the formula could be written.
/// </remarks>
internal sealed class PlayerCarryingCapacityModifiers(ScaledAmount flatTotal, ScaledPercent percentTotal)
{
    /// <summary>
    /// A Player who has researched nothing that touches carrying, which is every Player until T-19 lands the grant.
    /// </summary>
    public static PlayerCarryingCapacityModifiers None { get; } = new(ScaledAmount.Zero, ScaledPercent.Zero);

    /// <summary>
    /// What one individual of a design carries once this Player's modifiers are applied.
    /// </summary>
    /// <remarks>
    /// Exposed as well as the whole budget because it is what prices a casualty: a Force's budget falls by this much per individual wounded, and nothing can
    /// recover the figure from a budget of zero.
    /// </remarks>
    /// <param name="compiledCapacity">The design's own per-individual figure, from <c>CompiledUnitTemplate.CarryingCapacity</c>.</param>
    public ScaledAmount CalculatePerIndividual(ScaledAmount compiledCapacity)
    {
        return ForceCarryingCapacityCalculator.CalculatePerIndividual(compiledCapacity, flatTotal, percentTotal);
    }

    /// <summary>
    /// The whole budget of a Force of this size, built from a design with this per-individual figure.
    /// </summary>
    /// <param name="compiledCapacity">The design's own per-individual figure, from <c>CompiledUnitTemplate.CarryingCapacity</c>.</param>
    /// <param name="healthyCount">The Force's healthy individuals. The wounded carry nothing.</param>
    public ScaledAmount CalculateCapacity(ScaledAmount compiledCapacity, int healthyCount)
    {
        return ForceCarryingCapacityCalculator.CalculateForceCapacity(CalculatePerIndividual(compiledCapacity), healthyCount);
    }
}
