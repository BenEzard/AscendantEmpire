using AscendantEmpire.Application.Features.UnitComponents.Services;
using AscendantEmpire.Domain.Entities.UnitDesigns;

namespace AscendantEmpire.Tests.UnitDesigns.Compilation;

/// <summary>
/// Pure unit tests for <see cref="DrownableRule"/> — no database required.
/// </summary>
/// <remarks>
/// Every weight and power is raw Scale-1,000 fixed-point (1,000 raw = 1.0).
/// </remarks>
[TestFixture]
internal class DrownableRuleTests
{
    private const long _HUMAN_BODY_POWER = 7_000;

    [TestCase(1_500, false, Description = "A human with a spear and shield is under the limit, so can still swim.")]
    [TestCase(1_750, false, Description = "Exactly 25% of Power is still within the limit.")]
    [TestCase(1_751, true, Description = "The smallest weight over 25% of Power drowns, so no rounding may hide it.")]
    [TestCase(2_000, true, Description = "A human with a spear, shield and armour is too heavily loaded to swim.")]
    [TestCase(6_000, true, Description = "A settler's camping materials are far too heavy to swim with.")]
    public void ShouldDrownASwimmerOnlyOverAQuarterOfItsPower(long carriedWeight, bool expected)
    {
        string[] swimmingTagCodes = [CapabilityTagCodes.WATER_BORNE, CapabilityTagCodes.CAN_LEARN_SWIMMING];

        IEnumerable<bool> results = swimmingTagCodes.Select(tagCode => DrownableRule.IsDrownable([tagCode], bodyPowerRaw: _HUMAN_BODY_POWER, carriedWeightRaw: carriedWeight));

        Assert.That(results, Is.All.EqualTo(expected));
    }

    [Test, Description("A Unit that cannot swim is never drownable however much it carries, and amphibious is not a swimming tag.")]
    public void ShouldNeverDrownAUnitThatCannotSwim()
    {
        bool isDrownable = DrownableRule.IsDrownable([CapabilityTagCodes.AMPHIBIOUS], bodyPowerRaw: _HUMAN_BODY_POWER, carriedWeightRaw: _HUMAN_BODY_POWER);

        Assert.That(isDrownable, Is.False);
    }
}
