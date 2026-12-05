using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Tests.Features.Assets;

/// <summary>
/// Tests for <see cref="ForceCarryingCapacityCalculator"/>: <c>Base + Base × ΣPercent + ΣFlat</c>, floored at zero, times the healthy individuals.
/// </summary>
[TestFixture]
internal class ForceCarryingCapacityCalculatorTests
{
    /// <summary>
    /// The calibration's base: three Turns' food for one individual, which is what a body with no technology behind it states.
    /// </summary>
    private static readonly ScaledAmount _BASE = ScaledAmount.FromWhole(3);

    [Test, Description("With no technology a design's own figure is the whole of the per-individual capacity, which is the three-rations base the calibration sets.")]
    public void ShouldReturnCompiledFigureWhenNoModifiers()
    {
        ScaledAmount perIndividual = ForceCarryingCapacityCalculator.CalculatePerIndividual(_BASE, ScaledAmount.Zero, ScaledPercent.Zero);

        Assert.That(perIndividual, Is.EqualTo(_BASE));
    }

    [Test, Description("A flat grant adds capacity units straight on, so Baskets granting +2 takes a three-ration base to five.")]
    public void ShouldAddFlatCapacityWhenFlatGranted()
    {
        ScaledAmount perIndividual = ForceCarryingCapacityCalculator.CalculatePerIndividual(_BASE, ScaledAmount.FromWhole(2), ScaledPercent.Zero);

        Assert.That(perIndividual, Is.EqualTo(ScaledAmount.FromWhole(5)));
    }

    [Test, Description("A percentage scales the design's figure alone, so +50% of a three-ration base is 4.5 rather than a share of anything granted.")]
    public void ShouldScaleCompiledFigureOnlyWhenPercentGranted()
    {
        ScaledAmount perIndividual = ForceCarryingCapacityCalculator.CalculatePerIndividual(_BASE, ScaledAmount.Zero, ScaledPercent.FromWholePercent(50));

        Assert.That(perIndividual, Is.EqualTo(ScaledAmount.FromDecimal(4.5m)));
    }

    [Test, Description("The flat part is added after the percentage and so is never scaled by it, which is the formula every Player modifier family uses.")]
    public void ShouldApplyPercentBeforeFlatWhenBothGranted()
    {
        ScaledAmount perIndividual = ForceCarryingCapacityCalculator.CalculatePerIndividual(
            _BASE,
            ScaledAmount.FromWhole(2),
            ScaledPercent.FromWholePercent(100));

        Assert.That(perIndividual, Is.EqualTo(ScaledAmount.FromWhole(8)));
    }

    [Test, Description("Percentages sum rather than compound, so two +50% grants give +100% and not +125%.")]
    public void ShouldSumPercentagesWhenSeveralGranted()
    {
        ScaledPercent percentTotal = ScaledPercent.FromWholePercent(50) + ScaledPercent.FromWholePercent(50);

        ScaledAmount perIndividual = ForceCarryingCapacityCalculator.CalculatePerIndividual(_BASE, ScaledAmount.Zero, percentTotal);

        Assert.That(perIndividual, Is.EqualTo(ScaledAmount.FromWhole(6)));
    }

    [Test, Description("A summed penalty below -100% floors there, so a stacked penalty empties the budget rather than inverting it.")]
    public void ShouldFloorPercentAtMinusOneHundredWhenPenaltiesStack()
    {
        ScaledPercent percentTotal = ScaledPercent.FromWholePercent(-60) + ScaledPercent.FromWholePercent(-60);

        ScaledAmount perIndividual = ForceCarryingCapacityCalculator.CalculatePerIndividual(_BASE, ScaledAmount.Zero, percentTotal);

        Assert.That(perIndividual, Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("A flat penalty that outweighs the base leaves no capacity rather than a negative budget, since a Force cannot carry less than nothing.")]
    public void ShouldFloorAtZeroWhenFlatPenaltyExceedsBase()
    {
        ScaledAmount perIndividual = ForceCarryingCapacityCalculator.CalculatePerIndividual(_BASE, ScaledAmount.FromWhole(-10), ScaledPercent.Zero);

        Assert.That(perIndividual, Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("A Force's budget is its per-individual figure times its healthy individuals, since the wounded carry nothing.")]
    public void ShouldMultiplyByHealthyCountForForceCapacity()
    {
        ScaledAmount forceCapacity = ForceCarryingCapacityCalculator.CalculateForceCapacity(_BASE, healthyCount: 100);

        Assert.That(forceCapacity, Is.EqualTo(ScaledAmount.FromWhole(300)));
    }

    [Test, Description("A Force with no healthy individuals carries nothing, and a negative count is treated as none rather than subtracting capacity.")]
    public void ShouldReturnZeroWhenNoHealthyIndividuals()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ForceCarryingCapacityCalculator.CalculateForceCapacity(_BASE, healthyCount: 0), Is.EqualTo(ScaledAmount.Zero));
            Assert.That(ForceCarryingCapacityCalculator.CalculateForceCapacity(_BASE, healthyCount: -5), Is.EqualTo(ScaledAmount.Zero));
        }
    }

    [Test, Description("A capacity and a count whose product overflows a long saturates at the maximum rather than wrapping to a negative budget.")]
    public void ShouldSaturateWhenForceCapacityOverflows()
    {
        ScaledAmount forceCapacity = ForceCarryingCapacityCalculator.CalculateForceCapacity(
            ScaledAmount.FromRaw(long.MaxValue / 2),
            healthyCount: 1_000);

        Assert.That(forceCapacity, Is.EqualTo(ScaledAmount.FromRaw(long.MaxValue)));
    }
}
