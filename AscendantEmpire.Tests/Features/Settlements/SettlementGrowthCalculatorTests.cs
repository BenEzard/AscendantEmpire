using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Assets;

using static AscendantEmpire.Application.Features.Settlements.Classes.SettlementGrowthCalculator;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="SettlementGrowthCalculator"/>: how many people a Settlement's surplus adds in a Round, and how they are shared across its groups.
/// </summary>
/// <remarks>
/// No database - the calculator is pure. Which Settlements grow, and where the new people are written, are covered in <c>FeedSettlementsTests</c>. Expectations
/// are built from the calculator's own constants, so a retune does not fail them.
/// </remarks>
[TestFixture]
internal class SettlementGrowthCalculatorTests
{
    /// <summary>
    /// A headcount whose growth cap is exactly <see cref="MAX_GROWTH_RATE_PER_THOUSAND"/> people.
    /// </summary>
    private const int _THOUSAND_PEOPLE = 1_000;

    [Test, Description("Pins that a zero or negative surplus adds nobody, since shrinking happens only through starvation.")]
    public void ShouldAddNobodyWithoutASurplus()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CalculateNewPeople(ScaledAmount.Zero, _THOUSAND_PEOPLE), Is.Zero);
            Assert.That(CalculateNewPeople(ScaledAmount.Zero - ScaledAmount.FromWhole(FOOD_PER_NEW_PERSON), _THOUSAND_PEOPLE), Is.Zero);
        }
    }

    [Test, Description("Pins that a Settlement with no eligible healthy people adds nobody, however much food it has, since the floor of one needs parents.")]
    public void ShouldAddNobodyWithoutEligiblePeople()
    {
        Assert.That(CalculateNewPeople(ScaledAmount.FromWhole(FOOD_PER_NEW_PERSON * 100), eligibleHealthy: 0), Is.Zero);
    }

    [Test, Description("Pins that a large surplus is capped at the growth rate's share of the eligible healthy people.")]
    public void ShouldBeCappedByTheGrowthRate()
    {
        ScaledAmount surplus = ScaledAmount.FromWhole(FOOD_PER_NEW_PERSON * (MAX_GROWTH_RATE_PER_THOUSAND + 50));

        Assert.That(CalculateNewPeople(surplus, _THOUSAND_PEOPLE), Is.EqualTo(MAX_GROWTH_RATE_PER_THOUSAND));
    }

    [Test, Description("Pins that below the cap the surplus buys whole people only, so a part-person's worth of food is left unspent.")]
    public void ShouldBeLimitedByTheFood()
    {
        ScaledAmount surplus = ScaledAmount.FromWhole(FOOD_PER_NEW_PERSON * 2) + ScaledAmount.FromWhole(FOOD_PER_NEW_PERSON - 1);

        // A million people keep the cap far above two at any plausible rate.
        Assert.That(CalculateNewPeople(surplus, eligibleHealthy: 1_000_000), Is.EqualTo(2));
    }

    [Test, Description("Pins that the cap never falls below one, so a Settlement too small for the rate to reach a whole person still grows.")]
    public void ShouldLetASmallSettlementGrowByOne()
    {
        Assert.That(CalculateNewPeople(ScaledAmount.FromWhole(FOOD_PER_NEW_PERSON * 5), eligibleHealthy: 1), Is.EqualTo(1));
    }

    [Test, Description("Pins that the floor of one does not bypass the food: a small Settlement needs a whole person's worth of surplus to grow.")]
    public void ShouldNotGrowASmallSettlementOnTooLittleFood()
    {
        ScaledAmount surplus = ScaledAmount.FromWhole(FOOD_PER_NEW_PERSON) - ScaledAmount.FromRaw(1);

        Assert.That(CalculateNewPeople(surplus, eligibleHealthy: 1), Is.Zero);
    }

    [Test, Description("Pins that new people are shared across the groups in proportion to their healthy headcount.")]
    public void ShouldShareByHealthyHeadcount()
    {
        Assert.That(DistributeNewPopulationToGroups(10, [60, 30, 10]), Is.EqualTo(new[] { 6, 3, 1 }));
    }

    [Test, Description("Pins that what the per-group rounding leaves goes to the group with the most healthy people, the first of them on a tie.")]
    public void ShouldGiveTheRemainderToTheLargestGroup()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(DistributeNewPopulationToGroups(1, [10, 30, 20]), Is.EqualTo(new[] { 0, 1, 0 }));
            Assert.That(DistributeNewPopulationToGroups(5, [1, 1, 1]), Is.EqualTo(new[] { 3, 1, 1 }));
        }
    }

    [Test, Description("A full ration is growth as it ran before rations, so every group keeps its whole share.")]
    public void ShouldLeaveSharesAloneWhenEveryGroupIsOnAFullRation()
    {
        Assert.That(ApplyFertility([6, 3, 1], [Ration.Full, Ration.Full, Ration.Full]), Is.EqualTo(new[] { 6, 3, 1 }));
    }

    [Test, Description("Each group's children are cut by its own ration, so a short ration on one group leaves the others' children alone.")]
    public void ShouldCutEachGroupsChildrenByItsOwnRation()
    {
        int[] shares = [100, 100, 100];

        int[] expected = [100, 100 * RationEffects.FertilityPerThousand(Ration.Half) / RationEffects.PER_THOUSAND, 100 * RationEffects.FertilityPerThousand(Ration.ThreeQuarters) / RationEffects.PER_THOUSAND];

        Assert.That(ApplyFertility(shares, [Ration.Full, Ration.Half, Ration.ThreeQuarters]), Is.EqualTo(expected));
    }

    [Test, Description("Pins that sharing nobody gives every group nothing.")]
    public void ShouldShareNothingWhenNobodyIsNew()
    {
        Assert.That(DistributeNewPopulationToGroups(0, [10, 20]), Is.EqualTo(new[] { 0, 0 }));
    }
}
