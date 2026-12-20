using AscendantEmpire.Application.Features.Diplomacy.Classes;

namespace AscendantEmpire.Tests.Features.Diplomacy;

/// <summary>
/// Tests for <see cref="ContactReachRules"/>, which decides whom a Force is close enough to introduce itself to.
/// </summary>
[TestFixture]
internal class ContactReachRulesTests
{
    private const int _UNMET_PLAYER_ID = 2;
    private const int _MET_PLAYER_ID = 3;

    private static readonly HashSet<int> _UNMET = [_UNMET_PLAYER_ID];

    [Test, Description("A Force the Player can see is somebody to talk to.")]
    public void ShouldReachAnUnmetPlayerThroughASpottedForce()
    {
        Assert.That(ContactReachRules.FindPlayersInReach(_UNMET, [new ReachForce(_UNMET_PLAYER_ID, IsSpotted: true)], []), Is.EquivalentTo(new[] { _UNMET_PLAYER_ID }));
    }

    [Test, Description("Reaching somebody through a hidden Force would put a button on the toolbar that gives the Force away.")]
    public void ShouldNotReachAnUnmetPlayerThroughAnUnspottedForce()
    {
        Assert.That(ContactReachRules.FindPlayersInReach(_UNMET, [new ReachForce(_UNMET_PLAYER_ID, IsSpotted: false)], []), Is.Empty);
    }

    [Test, Description("Land somebody owns is a way to find them even with none of their Forces about.")]
    public void ShouldReachAnUnmetPlayerThroughOwnedLandInSight()
    {
        Assert.That(ContactReachRules.FindPlayersInReach(_UNMET, [], [new ReachTile(_UNMET_PLAYER_ID, [], IsInSight: true)]), Is.EquivalentTo(new[] { _UNMET_PLAYER_ID }));
    }

    [Test, Description("A Structure counts on its own, since it can stand on ground its owner does not hold.")]
    public void ShouldReachAnUnmetPlayerThroughAStructureInSight()
    {
        Assert.That(ContactReachRules.FindPlayersInReach(_UNMET, [], [new ReachTile(null, [_UNMET_PLAYER_ID], IsInSight: true)]), Is.EquivalentTo(new[] { _UNMET_PLAYER_ID }));
    }

    [Test, Description("Land the Player cannot see must not be hinted at, whoever owns it or has built on it.")]
    public void ShouldNotReachAnUnmetPlayerThroughLandOutOfSight()
    {
        Assert.That(ContactReachRules.FindPlayersInReach(_UNMET, [], [new ReachTile(_UNMET_PLAYER_ID, [_UNMET_PLAYER_ID], IsInSight: false)]), Is.Empty);
    }

    [Test, Description("People are introduced once, so somebody already met is never in reach again.")]
    public void ShouldNotReachAPlayerAlreadyMet()
    {
        Assert.That(
            ContactReachRules.FindPlayersInReach(_UNMET, [new ReachForce(_MET_PLAYER_ID, IsSpotted: true)], [new ReachTile(_MET_PLAYER_ID, [_MET_PLAYER_ID], IsInSight: true)]),
            Is.Empty);
    }
}
