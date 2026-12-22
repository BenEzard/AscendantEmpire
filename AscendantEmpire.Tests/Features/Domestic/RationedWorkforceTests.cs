using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Tests.Features.Domestic;

/// <summary>
/// Tests for <see cref="RationedWorkforce"/>: how many workers a Settlement's groups make once each is weighted by its ration's productivity.
/// </summary>
/// <remarks>
/// No database. Expectations come from <see cref="RationEffects"/>, so a retune does not fail them.
/// </remarks>
[TestFixture]
internal class RationedWorkforceTests
{
    [Test, Description("A full ration is the loop as it ran before rations, so every healthy person is one worker.")]
    public void ShouldCountEveryHealthyPersonWhenAllAreOnAFullRation()
    {
        Assert.That(RationedWorkforce.Calculate([(78, Ration.Full), (52, Ration.Full)]), Is.EqualTo(130));
    }

    [Test, Description("Rounding is once over the Settlement, so small groups on a short ration still add up to whole workers rather than each rounding to nobody.")]
    public void ShouldRoundOnceOverTheSettlementRatherThanPerGroup()
    {
        int productivity = RationEffects.ProductivityPerThousand(Ration.Half);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(productivity, Is.LessThan(RationEffects.PER_THOUSAND), "The fixture needs a single person on a half ration to round to nobody.");
            Assert.That(RationedWorkforce.Calculate([(1, Ration.Half), (1, Ration.Half), (1, Ration.Half)]), Is.EqualTo(3 * productivity / RationEffects.PER_THOUSAND));
        }
    }
}
