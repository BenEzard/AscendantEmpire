using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="SettlementHarvestCalculator"/> and <see cref="SettlementWorkAllocation"/>: how much of one resource a Settlement takes off one of its territory tiles in a Round.
/// </summary>
/// <remarks>
/// No database - both are pure. Which tiles are harvested, and where what is taken is banked, are covered in <c>HarvestSettlementTerritoryTests</c>. The food figures are
/// untouched Grassland: Forage 40, Hunt 70, Fodder 100. The material cases are Tundra Stone, whose seeded base is 2 and which <c>PrimitiveCrafting1</c>'s +900% lifts to 20.
/// </remarks>
[TestFixture]
internal class SettlementHarvestCalculatorTests
{
    private const int _POPULATION = 100;

    private static readonly ScaledAmount _TUNDRA_STONE = ScaledAmount.FromWhole(2);

    private static readonly ScaledPercent _PRIMITIVE_CRAFTING_PERCENT = ScaledPercent.FromWholePercent(900);

    [TestCase(40, 40, Description = "Pins that a Settlement of 100 takes Grassland's whole Forage of 40, since managed land gives its full yield.")]
    [TestCase(70, 70, Description = "Pins that a Settlement of 100 takes Grassland's whole Hunt of 70.")]
    [TestCase(100, 100, Description = "Pins that a Settlement of 100 takes Grassland's whole Fodder of 100, the staffed share and the yield being equal.")]
    public void ShouldTakeTheWholeYieldWhenTheCiviliansCanWorkIt(int yieldValue, int expected)
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(ScaledAmount.FromWhole(yieldValue), SettlementWorkAllocation.CiviliansOnTile(_POPULATION));

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(expected)));
    }

    [TestCase(40, Description = "Pins that a Settlement of 30 is capped at 30 Forage by its civilians.")]
    [TestCase(70, Description = "Pins that a Settlement of 30 is capped at 30 Hunt by its civilians.")]
    [TestCase(100, Description = "Pins that a Settlement of 30 is capped at 30 Fodder by its civilians.")]
    public void ShouldCapTheTakeAtTheStaffedShareWhenThePopulationIsSmall(int yieldValue)
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(ScaledAmount.FromWhole(yieldValue), SettlementWorkAllocation.CiviliansOnTile(30));

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(30 * SettlementHarvestCalculator.CIVILIAN_HARVEST_RATE)));
    }

    [Test, Description("Pins that a +20% Forage modifier reaches the Settlement through the yield, so Grassland Forage of 40 banks 48.")]
    public void ShouldTakeTheRaisedYieldWhenASustenanceModifierApplies()
    {
        ScaledAmount? yieldValue = YieldValueCalculator.CalculateEffectiveValue(ScaledAmount.FromWhole(40), ScaledAmount.Zero, ScaledPercent.FromWholePercent(20));

        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(yieldValue, SettlementWorkAllocation.CiviliansOnTile(_POPULATION));

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(48)));
    }

    [Test, Description("Pins that before PrimitiveCrafting1 a Settlement on Tundra takes the land's Stone of 2 every Round.")]
    public void ShouldTakeTheBaseMaterialYieldBeforePrimitiveCrafting1()
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(_TUNDRA_STONE, SettlementWorkAllocation.CiviliansOnTile(_POPULATION));

        Assert.That(take, Is.EqualTo(_TUNDRA_STONE));
    }

    [Test, Description("Pins that PrimitiveCrafting1's +900% reaches the Settlement through the yield, so Tundra Stone becomes 20 a Round.")]
    public void ShouldTakeTheRaisedYieldWhenPrimitiveCrafting1HasBeenGranted()
    {
        ScaledAmount? yieldValue = YieldValueCalculator.CalculateEffectiveValue(_TUNDRA_STONE, ScaledAmount.Zero, _PRIMITIVE_CRAFTING_PERCENT);

        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(yieldValue, SettlementWorkAllocation.CiviliansOnTile(_POPULATION));

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(20)));
    }

    [Test, Description("Pins that a Settlement with nobody in it harvests nothing, rather than falling back on the yield.")]
    public void ShouldTakeNothingWhenThePopulationIsZero()
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(ScaledAmount.FromWhole(70), SettlementWorkAllocation.CiviliansOnTile(0));

        Assert.That(take, Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("Pins that a resource the biome does not have is not harvested at all.")]
    public void ShouldTakeNothingWhenTheResourceIsAbsentFromTheBiome()
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(yieldValue: null, SettlementWorkAllocation.CiviliansOnTile(_POPULATION));

        Assert.That(take, Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("Pins that a yield of nothing takes nothing and never a negative amount.")]
    public void ShouldTakeNothingWhenTheYieldIsZero()
    {
        ScaledAmount take = SettlementHarvestCalculator.CalculateTake(ScaledAmount.Zero, SettlementWorkAllocation.CiviliansOnTile(_POPULATION));

        Assert.That(take, Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("Pins the current simplification - the whole population works every tile - which is the one thing a per-tile allocation would replace.")]
    public void ShouldStaffATileWithTheWholePopulationWhenTheSettlementIsInhabited()
    {
        Assert.That(SettlementWorkAllocation.CiviliansOnTile(_POPULATION), Is.EqualTo(_POPULATION));
    }

    [Test, Description("Pins that a population below zero staffs nothing, so corrupt data cannot produce a negative harvest.")]
    public void ShouldStaffNobodyWhenThePopulationIsNegative()
    {
        Assert.That(SettlementWorkAllocation.CiviliansOnTile(-5), Is.EqualTo(0));
    }
}
