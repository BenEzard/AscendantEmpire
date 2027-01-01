using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;
using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Tests.Features.ForceOrders.ContextActions;

/// <summary>
/// Pure unit tests for <see cref="InitiateBattleStrategy"/> — no database required, because the strategy reads only the context handed to it.
/// </summary>
[TestFixture]
internal class InitiateBattleStrategyTests
{
    private readonly InitiateBattleStrategy _strategy = new();

    private static ForceActionContext Context(bool hasSpottedEnemy, bool isInBattle = false, bool isBattleUnderWay = false, long campaignMovementRemaining = 1_000)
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
                CampaignMovementRemaining = campaignMovementRemaining,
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
            HasSpottedEnemyOnTile = hasSpottedEnemy,
            IsBattleUnderWayOnTile = isBattleUnderWay
        };
    }

    [Test, Description("The action type doubles as display order, so a wrong one would move the button as well as mislabel it.")]
    public void ShouldIdentifyItselfAsTheInitiateBattleAction()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(_strategy.ActionType, Is.EqualTo(ForceActionType.InitiateBattle));
            Assert.That(_strategy.Label, Is.EqualTo("Initiate Battle"));
        }
    }

    [Test, Description("With no spotted enemy the button is hidden rather than greyed out, since a greyed-out one would hint at a hidden Force.")]
    public void ShouldHideInitiateBattleWhenNoEnemyOnTheTileHasBeenSpotted()
    {
        Assert.That(_strategy.Evaluate(Context(hasSpottedEnemy: false)), Is.Null);
    }

    [Test, Description("A Force already fighting has the Battle button instead.")]
    public void ShouldHideInitiateBattleWhileTheForceIsInBattle()
    {
        Assert.That(_strategy.Evaluate(Context(hasSpottedEnemy: true, isInBattle: true)), Is.Null);
    }

    [TestCase(1_000, Description = "A spotted enemy on the tile can be attacked.")]
    [TestCase(-500, Description = "Attacking where the Force already stands costs no movement, so movement debt does not block it.")]
    public void ShouldOfferInitiateBattleAgainstASpottedEnemy(long campaignMovementRemaining)
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(hasSpottedEnemy: true, campaignMovementRemaining: campaignMovementRemaining));

        Assert.That(result?.IsEnabled, Is.True);
    }

    [Test, Description("A tile holds one battle at a time, so a second cannot be started and the player is told why.")]
    public void ShouldBlockInitiateBattleWhileABattleIsUnderWayOnTheTile()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(hasSpottedEnemy: true, isBattleUnderWay: true));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result?.IsEnabled, Is.False);
            Assert.That(result?.DisabledReasons, Has.Count.EqualTo(1));
        }
    }
}
