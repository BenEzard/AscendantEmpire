using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Tests.Features.Maps.Biomes;

/// <summary>
/// Tests for <see cref="LabourRequirementCalculator"/>: a biome's labour requirement with a Player's modifiers applied.
/// </summary>
/// <remarks>No database - the calculator is pure. The base is Grassland's seeded 40.</remarks>
[TestFixture]
internal class LabourRequirementCalculatorTests
{
    private const int _BASE = 40;

    [Test, Description("Pins that with no modifiers the requirement is the biome's base.")]
    public void ShouldAnswerTheBaseWhenNoModifierApplies()
    {
        Assert.That(LabourRequirementCalculator.CalculateRequirement(_BASE, ScaledAmount.Zero, ScaledPercent.FromRaw(0)), Is.EqualTo(_BASE));
    }

    [Test, Description("Pins the Base + Base x Percent + Flat shape: -25% and -5 flat lower 40 to 25.")]
    public void ShouldApplyThePercentToTheBaseAndAddTheFlat()
    {
        int requirement = LabourRequirementCalculator.CalculateRequirement(_BASE, ScaledAmount.FromWhole(-5), ScaledPercent.FromWholePercent(-25));

        Assert.That(requirement, Is.EqualTo(25));
    }

    [Test, Description("Pins that a part-worker rounds up, since a tile is not fully worked until someone covers that part: -10% of 45 is 40.5, which needs 41.")]
    public void ShouldRoundAPartWorkerUp()
    {
        int requirement = LabourRequirementCalculator.CalculateRequirement(45, ScaledAmount.Zero, ScaledPercent.FromWholePercent(-10));

        Assert.That(requirement, Is.EqualTo(41));
    }

    [Test, Description("Pins that no stack of reductions makes a tile free to work: the requirement is floored at one worker.")]
    public void ShouldFloorTheRequirementAtOneWorker()
    {
        int requirement = LabourRequirementCalculator.CalculateRequirement(_BASE, ScaledAmount.FromWhole(-100), ScaledPercent.FromWholePercent(-90));

        Assert.That(requirement, Is.EqualTo(LabourRequirementCalculator.MINIMUM_REQUIREMENT));
    }

    [Test, Description("Pins that a penalty raises the requirement, so +50% on 40 needs 60.")]
    public void ShouldRaiseTheRequirementWhenAPenaltyApplies()
    {
        int requirement = LabourRequirementCalculator.CalculateRequirement(_BASE, ScaledAmount.Zero, ScaledPercent.FromWholePercent(50));

        Assert.That(requirement, Is.EqualTo(60));
    }
}
