using AscendantEmpire.Application.Features.Diplomacy.Classes;
using AscendantEmpire.Domain.Entities.Games;

namespace AscendantEmpire.Tests.Features.Diplomacy;

/// <summary>
/// Tests for <see cref="FirstContactRewards"/>, which prices an introduction by how much of an identity it reveals.
/// </summary>
[TestFixture]
internal class FirstContactRewardsTests
{
    [Test, Description("The Player who makes contact earns the larger share, and the figure the technologies are priced against is the one the design agreed.")]
    public void ShouldRewardTheInitiatorWithTwoPointsPerIdentityItem()
    {
        Assert.That(FirstContactRewards.InitiatorPoints, Is.EqualTo(18));
    }

    [Test, Description("The other Player earns enough for one introduction to fill Early Diplomacy's experience bucket on its own.")]
    public void ShouldRewardTheOtherPlayerWithOnePointPerIdentityItem()
    {
        Assert.That(FirstContactRewards.OtherPoints, Is.EqualTo(9));
    }

    [Test, Description("Every item is something a Player really has, so the experience cannot be padded by a name that no longer reveals anything.")]
    public void ShouldNameOnlyRealPlayerProperties()
    {
        Assert.That(FirstContactRewards.IDENTITY_ITEMS.Where(item => typeof(Player).GetProperty(item) is null), Is.Empty);
    }
}
