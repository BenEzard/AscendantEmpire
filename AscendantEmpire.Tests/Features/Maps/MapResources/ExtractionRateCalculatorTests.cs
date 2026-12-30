using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Tests.Features.Maps.MapResources;

/// <summary>
/// Tests for <see cref="ExtractionRateCalculator"/>: the strip rate a Player works a kind of MapResource at, from its base and the Player's summed modifiers.
/// </summary>
/// <remarks>
/// No database - the calculator is pure. The base is an example of 20%.
/// </remarks>
[TestFixture]
internal class ExtractionRateCalculatorTests
{
    private static readonly ScaledPercent _BASE = ScaledPercent.FromWholePercent(20);

    [TestCase(0, 0, 20, Description = "Pins that no modifiers leave the base rate.")]
    [TestCase(50, 0, 30, Description = "Pins that a percentage applies to the base: +50% of 20% is 30%.")]
    [TestCase(0, 5, 25, Description = "Pins that a flat value adds percentage points: +5 points on 20% is 25%.")]
    [TestCase(0, -30, 0, Description = "Pins that the rate is floored at 0, so no stack of penalties makes a Settlement put a patch back.")]
    public void ShouldApplyTheModifiersToTheBaseRate(int percent, int flatPoints, int expected)
    {
        ScaledPercent rate = ExtractionRateCalculator.CalculateStripRate(_BASE, ScaledPercent.FromWholePercent(flatPoints), ScaledPercent.FromWholePercent(percent));

        Assert.That(rate, Is.EqualTo(ScaledPercent.FromWholePercent(expected)));
    }
}
