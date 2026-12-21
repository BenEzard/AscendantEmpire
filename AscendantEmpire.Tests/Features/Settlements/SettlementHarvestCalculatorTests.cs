using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="SettlementHarvestCalculator"/>: how much of one resource a Settlement takes off one of its territory tiles in a Round.
/// </summary>
/// <remarks>
/// No database - the calculator is pure. Which tiles are worked, and where what is taken is banked, are covered in <c>HarvestSettlementTerritoryTests</c>. The tile
/// needs 40 workers, Grassland's seeded requirement.
/// </remarks>
[TestFixture]
internal class SettlementHarvestCalculatorTests
{
    private const int _REQUIREMENT = 40;

    [TestCase(40, Description = "Pins that a tile worked by exactly its requirement gives its whole yield.")]
    [TestCase(400, Description = "Pins that workers beyond the requirement add nothing, since one crew works the whole tile.")]
    public void ShouldTakeTheWholeYieldWhenTheTileIsFullyStaffed(long workers)
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(ScaledAmount.FromWhole(70), workers, _REQUIREMENT);

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(70)));
    }

    [TestCase(10, 25, Description = "Pins that a quarter of the requirement takes a quarter of a yield of 100.")]
    [TestCase(30, 75, Description = "Pins that three quarters of the requirement takes three quarters of a yield of 100.")]
    public void ShouldTakeTheStaffedShareWhenTheTileIsPartlyStaffed(long workers, int expected)
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(ScaledAmount.FromWhole(100), workers, _REQUIREMENT);

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(expected)));
    }

    [Test, Description("Pins that a staffed share keeps its fraction, so one worker of 40 on a yield of 70 takes 1.75 rather than rounding to a whole unit.")]
    public void ShouldKeepTheFractionWhenTheStaffedShareIsNotWhole()
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(ScaledAmount.FromWhole(70), workers: 1, _REQUIREMENT);

        Assert.That(take, Is.EqualTo(ScaledAmount.FromDecimal(1.75m)));
    }

    [Test, Description("Pins that a +20% Forage modifier reaches the Settlement through the yield, so a fully worked Grassland Forage of 40 banks 48.")]
    public void ShouldTakeTheRaisedYieldWhenAModifierApplies()
    {
        ScaledAmount? yieldValue = YieldValueCalculator.CalculateEffectiveValue(ScaledAmount.FromWhole(40), ScaledAmount.Zero, ScaledPercent.FromWholePercent(20));

        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(yieldValue, _REQUIREMENT, _REQUIREMENT);

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(48)));
    }

    [Test, Description("Pins that a tile nobody works gives nothing, rather than falling back on the yield.")]
    public void ShouldTakeNothingWhenNobodyWorksTheTile()
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(ScaledAmount.FromWhole(70), workers: 0, _REQUIREMENT);

        Assert.That(take, Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("Pins that a negative worker count, which only corrupt data could give, takes nothing rather than a negative amount.")]
    public void ShouldTakeNothingWhenTheWorkersAreNegative()
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(ScaledAmount.FromWhole(70), workers: -5, _REQUIREMENT);

        Assert.That(take, Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("Pins that a resource the biome does not have is not harvested at all.")]
    public void ShouldTakeNothingWhenTheResourceIsAbsentFromTheBiome()
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(yieldValue: null, _REQUIREMENT, _REQUIREMENT);

        Assert.That(take, Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("Pins that a yield of nothing takes nothing and never a negative amount.")]
    public void ShouldTakeNothingWhenTheYieldIsZero()
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(ScaledAmount.Zero, _REQUIREMENT, _REQUIREMENT);

        Assert.That(take, Is.EqualTo(ScaledAmount.Zero));
    }
}
