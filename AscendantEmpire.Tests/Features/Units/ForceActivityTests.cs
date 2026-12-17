using AscendantEmpire.Application.Features.Units.Classes;

namespace AscendantEmpire.Tests.Features.Units;

/// <summary>
/// Tests for <see cref="ForceActivity"/>: whether a Unit took no actions in its last Turn, judged on the movement it spent rather than the tiles it left.
/// </summary>
[TestFixture]
internal class ForceActivityTests
{
    [Test, Description("A Unit that spent nothing of what it opened its Turn with took no actions.")]
    public void ShouldTakeNoActionsWhenNothingWasSpent()
    {
        Assert.That(ForceActivity.TookNoActions(campaignMovementRemaining: 5_000, campaignMovementAtTurnStart: 5_000), Is.True);
    }

    [Test, Description("Spending any movement at all is an action.")]
    public void ShouldActWhenAnyMovementWasSpent()
    {
        Assert.That(ForceActivity.TookNoActions(campaignMovementRemaining: 4_000, campaignMovementAtTurnStart: 5_000), Is.False);
    }

    [Test, Description("Building a Settlement zeroes movement without leaving the tile, and still counts as acting.")]
    public void ShouldActWhenConstructionZeroedTheMovement()
    {
        Assert.That(ForceActivity.TookNoActions(campaignMovementRemaining: 0, campaignMovementAtTurnStart: 5_000), Is.False);
    }

    [Test, Description("A Unit that opened its Turn in movement debt is still working off a costly step, so it is acting even though nothing changed.")]
    public void ShouldActWhenTheTurnOpenedInDebt()
    {
        Assert.That(ForceActivity.TookNoActions(campaignMovementRemaining: -2_000, campaignMovementAtTurnStart: -2_000), Is.False);
    }

    [Test, Description("A Unit that opened its Turn with nothing could not have chosen to act, and reads as acting, which is also what a pre-existing Unit's default reads as.")]
    public void ShouldActWhenTheTurnOpenedAtZero()
    {
        Assert.That(ForceActivity.TookNoActions(campaignMovementRemaining: 0, campaignMovementAtTurnStart: 0), Is.False);
    }
}
