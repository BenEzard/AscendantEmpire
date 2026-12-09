using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Tests.Features.Maps.Biomes;

/// <summary>
/// Tests for <see cref="YieldValueCalculator"/>: the formula that turns a biome's base yield and a Player's summed modifiers into their effective value.
/// </summary>
/// <remarks>
/// <para>
/// No database - the calculator is pure. Summing the modifiers (and which ones apply) is the reader's job, and is covered in <c>PlayerYieldValueReaderTests</c>.
/// </para>
/// <para>
/// The food cases start from a base of 400, so a result that scaled the flat part, or skipped a floor, lands on a number no correct calculation could. The material
/// cases start from Tundra's Stone of 2.
/// </para>
/// </remarks>
[TestFixture]
internal class YieldValueCalculatorTests
{
    private static readonly ScaledAmount _BASE_VALUE = ScaledAmount.FromWhole(400);

    private static readonly ScaledAmount _TUNDRA_STONE = ScaledAmount.FromWhole(2);

    [Test, Description("A material takes a flat and a percent modifier by the same formula as food: 2 + 900% of 2 + 3 is 23, so materials need no formula of their own.")]
    public void ShouldApplyBothPartsToAMaterialBase()
    {
        ScaledAmount? effectiveValue = YieldValueCalculator.CalculateEffectiveValue(_TUNDRA_STONE, ScaledAmount.FromWhole(3), ScaledPercent.FromWholePercent(900));

        Assert.That(effectiveValue, Is.EqualTo(ScaledAmount.FromWhole(23)));
    }

    [Test, Description("A base of 0 can be raised by a flat modifier, because 0 means the biome has the resource but yields none, which is not the same as null.")]
    public void ShouldRaiseAZeroBaseWhenAFlatModifierApplies()
    {
        ScaledAmount? effectiveValue = YieldValueCalculator.CalculateEffectiveValue(ScaledAmount.Zero, ScaledAmount.FromWhole(5), ScaledPercent.FromWholePercent(900));

        Assert.That(effectiveValue, Is.EqualTo(ScaledAmount.FromWhole(5)));
    }

    [Test, Description("With no modifiers the effective value is the biome's base, since every Player starts from the same biome values.")]
    public void ShouldReturnTheBaseWhenThereAreNoModifiers()
    {
        ScaledAmount? effectiveValue = YieldValueCalculator.CalculateEffectiveValue(_BASE_VALUE, ScaledAmount.Zero, ScaledPercent.Zero);

        Assert.That(effectiveValue, Is.EqualTo(ScaledAmount.FromWhole(400)));
    }

    [Test, Description("A flat modifier is added straight onto the base.")]
    public void ShouldAddTheFlatTotalWhenOnlyAFlatModifierApplies()
    {
        ScaledAmount? effectiveValue = YieldValueCalculator.CalculateEffectiveValue(_BASE_VALUE, ScaledAmount.FromWhole(50), ScaledPercent.Zero);

        Assert.That(effectiveValue, Is.EqualTo(ScaledAmount.FromWhole(450)));
    }

    [Test, Description("A percentage modifier adds that share of the base: +25% of 400 is 100.")]
    public void ShouldAddTheShareOfTheBaseWhenOnlyAPercentageModifierApplies()
    {
        ScaledAmount? effectiveValue = YieldValueCalculator.CalculateEffectiveValue(_BASE_VALUE, ScaledAmount.Zero, ScaledPercent.FromWholePercent(25));

        Assert.That(effectiveValue, Is.EqualTo(ScaledAmount.FromWhole(500)));
    }

    [Test, Description("The percentage scales the base only, never the flat part: 400 + 25% of 400 + 50 is 550, where scaling the flat part too would give 562.5.")]
    public void ShouldNotScaleTheFlatTotalWhenBothKindsApply()
    {
        ScaledAmount? effectiveValue = YieldValueCalculator.CalculateEffectiveValue(_BASE_VALUE, ScaledAmount.FromWhole(50), ScaledPercent.FromWholePercent(25));

        Assert.That(effectiveValue, Is.EqualTo(ScaledAmount.FromWhole(550)));
    }

    [Test, Description("A resource the biome does not have stays absent whatever the modifiers say, because null means it can never gain a value.")]
    public void ShouldReturnNullWhenTheBaseIsNull()
    {
        ScaledAmount? effectiveValue = YieldValueCalculator.CalculateEffectiveValue(null, ScaledAmount.FromWhole(50), ScaledPercent.FromWholePercent(25));

        Assert.That(effectiveValue, Is.Null);
    }

    [Test, Description("Percentage penalties are floored at -100%, so -150% removes the base and no more, and a +50 flat bonus still leaves 50 rather than nothing.")]
    public void ShouldFloorThePercentageTotalAtMinusOneHundredPercentWhenPenaltiesExceedIt()
    {
        ScaledAmount? effectiveValue = YieldValueCalculator.CalculateEffectiveValue(_BASE_VALUE, ScaledAmount.FromWhole(50), ScaledPercent.FromWholePercent(-150));

        Assert.That(effectiveValue, Is.EqualTo(ScaledAmount.FromWhole(50)));
    }

    [Test, Description("The effective value is floored at 0, so flat penalties larger than the base cannot leave a negative amount of food on a tile.")]
    public void ShouldFloorTheEffectiveValueAtZeroWhenFlatPenaltiesExceedTheBase()
    {
        ScaledAmount? effectiveValue = YieldValueCalculator.CalculateEffectiveValue(_BASE_VALUE, ScaledAmount.FromWhole(-500), ScaledPercent.Zero);

        Assert.That(effectiveValue, Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("What is available is the Player's effective value less what has been taken from the tile, since Taken is stored Player-neutral.")]
    public void ShouldSubtractTakenFromTheEffectiveValueWhenWorkingOutWhatIsAvailable()
    {
        ScaledAmount? availableValue = YieldValueCalculator.CalculateAvailableValue(_BASE_VALUE, ScaledAmount.FromWhole(66));

        Assert.That(availableValue, Is.EqualTo(ScaledAmount.FromWhole(334)));
    }

    [Test, Description("A stronger Player can take more than a weaker Player's effective value, and the weaker Player then sees 0 rather than a negative amount.")]
    public void ShouldFloorTheAvailableValueAtZeroWhenTakenExceedsTheEffectiveValue()
    {
        ScaledAmount? availableValue = YieldValueCalculator.CalculateAvailableValue(_BASE_VALUE, ScaledAmount.FromWhole(500));

        Assert.That(availableValue, Is.EqualTo(ScaledAmount.Zero));
    }

    [Test, Description("A resource the biome does not have stays null when working out what is available, so it is never mistaken for a stripped tile showing 0.")]
    public void ShouldReturnNullAvailableValueWhenTheEffectiveValueIsNull()
    {
        ScaledAmount? availableValue = YieldValueCalculator.CalculateAvailableValue(null, ScaledAmount.Zero);

        Assert.That(availableValue, Is.Null);
    }
}
