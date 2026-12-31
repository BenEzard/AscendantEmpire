using AscendantEmpire.Application.Features.ForceOrders.BattleActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;

namespace AscendantEmpire.Tests.Features.ForceOrders.BattleActions;

/// <summary>
/// Tests for <see cref="BattleSplitRules"/>: when a deployed Force is offered a split, and why it may not take it.
/// </summary>
[TestFixture]
internal class BattleSplitRulesTests
{
    [Test, Description("A Force with nothing to cut between or within its Units has the button left out, rather than greyed out.")]
    public void ShouldOfferASplitOnlyWhenThereIsSomethingToCut([Values(1, 2, 3)] int unitCount, [Values] bool hasFormations)
    {
        BattleSplitMember[] members = [.. Enumerable.Range(1, unitCount).Select(id => new BattleSplitMember($"Spearman #{id}", 6_000, hasFormations))];

        ForceActionAvailability? availability = BattleSplitRules.Evaluate(members, isOwnTurn: true, hasOpenTile: true);

        Assert.That(availability is not null, Is.EqualTo(unitCount > 1 || hasFormations));
    }

    [Test, Description("Exactly 1 movement point is enough, because that is what a Unit pays to stay.")]
    public void ShouldAllowASplitWithOneMovementPointEach()
    {
        ForceActionAvailability? availability = BattleSplitRules.Evaluate(
            [new BattleSplitMember("Spearman #1", 1_000, HasFormations: false), new BattleSplitMember("Horseman #2", 1_000, HasFormations: false)],
            isOwnTurn: true,
            hasOpenTile: true);

        Assert.That(availability?.IsEnabled, Is.True);
    }

    [Test, Description("Every reason is given at once, and each Unit that is short of movement is named.")]
    public void ShouldGiveEveryReasonASplitIsBlocked()
    {
        ForceActionAvailability? availability = BattleSplitRules.Evaluate(
            [
                new BattleSplitMember("Spearman #1", 999, HasFormations: false),
                new BattleSplitMember("Horseman #2", 1_000, HasFormations: false),
                new BattleSplitMember("Archer #3", 0, HasFormations: false)
            ],
            isOwnTurn: false,
            hasOpenTile: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(availability?.IsEnabled, Is.False);
            Assert.That(availability?.DisabledReasons, Is.EqualTo(new[]
            {
                "You can only split a force during your own battle turn.",
                "Spearman #1 needs 1 movement point to split.",
                "Archer #3 needs 1 movement point to split.",
                "None of this force can split off to any of the tiles around it."
            }));
        }
    }
}
