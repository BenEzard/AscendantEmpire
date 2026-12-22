using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Assets;

using static AscendantEmpire.Application.Features.Domestic.Classes.RationEffects;

namespace AscendantEmpire.Tests.Features.Domestic;

/// <summary>
/// Tests for <see cref="RationEffects"/>: what a ration does to a group's meal, its work and its children.
/// </summary>
/// <remarks>
/// No database. The tables are tuning values, so these pin only what must hold whatever the numbers are.
/// </remarks>
[TestFixture]
internal class RationEffectsTests
{
    private static readonly Ration[] _RATIONS_IN_ORDER = [.. Enum.GetValues<Ration>().OrderBy(ration => (int)ration)];

    [Test, Description("A full ration is the loop as it ran before rations existed, so it changes neither the meal, the work nor the children.")]
    public void ShouldLeaveAFullRationUnchanged()
    {
        ScaledAmount meal = ScaledAmount.FromWhole(37);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ProductivityPerThousand(Ration.Full), Is.EqualTo(PER_THOUSAND));
            Assert.That(FertilityPerThousand(Ration.Full), Is.EqualTo(PER_THOUSAND));
            Assert.That(ScaleMeal(meal, Ration.Full), Is.EqualTo(meal));
        }
    }

    [Test, Description("Feeding a group less can never make it work harder or have more children, or a short ration would pay for itself.")]
    public void ShouldNeverWorkOrBreedMoreOnASmallerRation()
    {
        for (int index = 1; index < _RATIONS_IN_ORDER.Length; index++)
        {
            Ration smaller = _RATIONS_IN_ORDER[index - 1];
            Ration larger = _RATIONS_IN_ORDER[index];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ProductivityPerThousand(smaller), Is.LessThanOrEqualTo(ProductivityPerThousand(larger)), $"{smaller} against {larger}");
                Assert.That(FertilityPerThousand(smaller), Is.LessThanOrEqualTo(FertilityPerThousand(larger)), $"{smaller} against {larger}");
            }
        }
    }

    [Test, Description("A ration is a share of the full requirement, so the meal is the full meal times that share.")]
    public void ShouldScaleTheMealByTheRationsShare()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ScaleMeal(ScaledAmount.FromWhole(100), Ration.Half), Is.EqualTo(ScaledAmount.FromWhole(50)));
            Assert.That(ScaleMeal(ScaledAmount.FromWhole(100), Ration.Generous), Is.EqualTo(ScaledAmount.FromWhole(125)));
            Assert.That(ScaleMeal(ScaledAmount.FromWhole(100), Ration.Quarter), Is.EqualTo(ScaledAmount.FromWhole(25)));
        }
    }

    [Test, Description("Growth is already bounded by surplus food, so a generous ration buys work but never more children than a full one.")]
    public void ShouldNotGrowFasterOnAGenerousRation()
    {
        Assert.That(FertilityPerThousand(Ration.Generous), Is.LessThanOrEqualTo(PER_THOUSAND));
    }
}
