using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

namespace AscendantEmpire.Tests.Features.ForceOrders.ContextActions;

/// <summary>
/// Pure unit tests for <see cref="MakeContactStrategy"/> — no database required, because the strategy reads only the context handed to it.
/// </summary>
[TestFixture]
internal class MakeContactStrategyTests
{
    private readonly MakeContactStrategy _strategy = new();

    private static ForceActionContext Context(bool canMakeContact, bool isInBattle = false)
    {
        return new ForceActionContext
        {
            SelectedForce = new ForceActionForce
            {
                UnitInstanceId = 5,
                PlayerId = 1,
                CampaignMapTileId = 112,
                CommandId = 7,
                DisplayName = "Warrior",
                HealthyCount = 50,
                InjuredCount = 0,
                CampaignMovementRemaining = 0,
                CampaignMovementPoints = 1_000,
                Organisation = null,
                CapabilityTagCodes = [],
                TileIsWater = false,
                TileGeographyIsTraversable = true,
                TileGeographyName = "Flat",
                IsInBattle = isInBattle
            },
            OtherForcesOnTile = [],
            TakeableMapResourcesOnTile = [],
            TileAssetsOnTile = [],
            CanMakeContact = canMakeContact
        };
    }

    [Test, Description("With nobody in reach the button is hidden rather than greyed out, since a greyed-out one would hint that there is somebody to find.")]
    public void ShouldHideMakeContactWhenNobodyIsInReach()
    {
        Assert.That(_strategy.Evaluate(Context(canMakeContact: false)), Is.Null);
    }

    [Test, Description("A Force in battle has no chance to introduce itself.")]
    public void ShouldHideMakeContactWhileTheForceIsInBattle()
    {
        Assert.That(_strategy.Evaluate(Context(canMakeContact: true, isInBattle: true)), Is.Null);
    }

    [Test, Description("Talking costs no movement, so a Force that has spent all of its own may still make contact.")]
    public void ShouldOfferMakeContactWhenAnUnmetPeopleIsInReach()
    {
        Assert.That(_strategy.Evaluate(Context(canMakeContact: true))?.IsEnabled, Is.True);
    }

    [Test, Description("A builder takes no orders, but meeting a stranger who walks up is not one.")]
    public void ShouldOfferMakeContactWhileBuilding()
    {
        Assert.That(_strategy.IsOfferedWhileBuilding, Is.True);
    }
}
