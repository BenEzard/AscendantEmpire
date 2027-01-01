using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;
using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Tests.Features.ForceOrders.ContextActions;

/// <summary>
/// Pure unit tests for <see cref="TakeResourcesStrategy"/> — no database required, because the strategy reads only the context handed to it.
/// </summary>
/// <remarks>
/// What makes a MapResource takeable at all is settled before the strategy sees it, so nothing here authors a quantity or a switch. These pin the
/// structural cases that hide the button, the cargo that offers it without a MapResource, and the conditions that grey it out.
/// </remarks>
[TestFixture]
internal class TakeResourcesStrategyTests
{
    private const long _FULL_CAMPAIGN_MOVEMENT = 1_000;

    private TakeResourcesStrategy _strategy = null!;

    [SetUp]
    public void SetUp()
    {
        _strategy = new TakeResourcesStrategy();
    }

    #region Helpers

    /// <summary>Builds a Force, defaulting to the selected one: healthy, not yet moved and carrying nothing.</summary>
    private static ForceActionForce Force(
        int healthyCount = 20,
        long campaignMovementRemaining = _FULL_CAMPAIGN_MOVEMENT,
        bool isInBattle = false,
        long carriedWeightRaw = 0,
        int unitInstanceId = 5)
    {
        return new ForceActionForce
        {
            UnitInstanceId = unitInstanceId,
            PlayerId = 1,
            CampaignMapTileId = 112,
            CommandId = 7,
            DisplayName = "Warrior",
            HealthyCount = healthyCount,
            InjuredCount = 0,
            CampaignMovementRemaining = campaignMovementRemaining,
            CampaignMovementPoints = _FULL_CAMPAIGN_MOVEMENT,
            CarriedWeightRaw = carriedWeightRaw,
            Organisation = null,
            // Taking reads none of these; they are here because the record requires them.
            CapabilityTagCodes = [],
            TileIsWater = false,
            TileGeographyIsTraversable = true,
            TileGeographyName = "Flat",
            IsInBattle = isInBattle
        };
    }

    /// <summary>A takeable berry patch, standing in for whatever the reader found on the tile.</summary>
    private static TakeableMapResource Berries()
    {
        return new TakeableMapResource(
            MapResourceInstanceId: 41,
            MapResourceTypeId: 3,
            Slot: 1,
            DisplayName: "Berries",
            IconPath: "/map-resources/berries.png",
            QuantityRaw: 10_000_000,
            EstimationFuzzyFactor: 0.1m,
            Yields:
            [
                new TakeableMapResourceYield(
                    AssetId: 7,
                    AssetDisplayName: "Berries",
                    AssetIconPath: "/assets/berries.png",
                    AmountPerUnit: 1_000,
                    CarryingWeight: 1_000)
            ]);
    }

    private static ForceActionContext Context(ForceActionForce force, params TakeableMapResource[] takeable)
    {
        return new ForceActionContext { SelectedForce = force, OtherForcesOnTile = [], TakeableMapResourcesOnTile = takeable, TileAssetsOnTile = [] };
    }

    private static ForceActionContext ContextWithTileMate(ForceActionForce force, ForceActionForce tileMate, bool tileMateIsSelected)
    {
        return new ForceActionContext
        {
            SelectedForce = force,
            OtherForcesOnTile = [tileMate],
            OtherSelectedForcesOnTile = tileMateIsSelected ? [tileMate] : [],
            TakeableMapResourcesOnTile = [],
            TileAssetsOnTile = []
        };
    }

    #endregion

    #region Identity

    [Test, Description("The action type doubles as display order, so a wrong one would move the button as well as mislabel it.")]
    public void ShouldIdentifyItselfAsTheManageCargoAction()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(_strategy.ActionType, Is.EqualTo(ForceActionType.TakeResources));
            Assert.That(_strategy.Label, Is.EqualTo("Manage Cargo"));
        }
    }

    #endregion

    #region Hidden

    [Test, Description("Most tiles hold nothing takeable and no one carrying anything, so the button is hidden rather than greyed — a disabled button on every empty tile is the wall the three-state return exists to avoid.")]
    public void ShouldHideTheActionWhenThereIsNoCargoToManage()
    {
        ForceActionAvailability? result = _strategy.Evaluate(ContextWithTileMate(Force(), Force(unitInstanceId: 6), tileMateIsSelected: true));

        Assert.That(result, Is.Null);
    }

    [Test, Description("The dialog plans only the selection, so cargo on an unselected tile-mate leaves an empty Force with nothing to manage.")]
    public void ShouldHideTheActionWhenOnlyAnUnselectedTileMateCarriesCargo()
    {
        ForceActionAvailability? result = _strategy.Evaluate(
            ContextWithTileMate(Force(), Force(unitInstanceId: 6, carriedWeightRaw: 1_000), tileMateIsSelected: false));

        Assert.That(result, Is.Null);
    }

    [Test, Description("A Force in battle stays hidden even when it carries cargo, since the battle rule comes first.")]
    public void ShouldHideTheActionFromACargoCarryingForceInBattle()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(isInBattle: true, carriedWeightRaw: 1_000)));

        Assert.That(result, Is.Null);
    }

    [Test, Description("A Force fighting a battle is not foraging through it, and nothing it can do this turn changes that, so it is hidden the button.")]
    public void ShouldHideTheActionWhenTheForceIsInBattle()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(isInBattle: true), Berries()));

        Assert.That(result, Is.Null);
    }

    #endregion

    #region Offered

    [Test, Description("The ordinary success case: a healthy, unmoved Force on a tile with something takeable comes back enabled, no reasons.")]
    public void ShouldOfferTheActionToAHealthyUnmovedForce()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(), Berries()));

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.IsEnabled, Is.True);
            Assert.That(result.DisabledReasons, Is.Empty);
        }
    }

    [Test, Description("A Force carrying cargo on a bare tile can still drop or hand it on, so the action is offered without a MapResource.")]
    public void ShouldOfferTheActionToACargoCarryingForceOnABareTile()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(carriedWeightRaw: 1_000)));

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.IsEnabled, Is.True);
    }

    [Test, Description("A pile someone dropped is something to pick up, so an empty Force on a tile with nothing else is offered the action.")]
    public void ShouldOfferTheActionToAnEmptyForceOnATileWithOnlyAPile()
    {
        var context = new ForceActionContext
        {
            SelectedForce = Force(),
            OtherForcesOnTile = [],
            TakeableMapResourcesOnTile = [],
            TileAssetsOnTile = [new TileAssetPile(CampaignMapId: 112, AssetId: 7, AssetDisplayName: "Berries", AssetIconPath: "/assets/berries.png", QuantityRaw: 5_000, CarryingWeightRaw: 1_000)]
        };

        ForceActionAvailability? result = _strategy.Evaluate(context);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.IsEnabled, Is.True);
    }

    [Test, Description("An empty Force selected with one carrying cargo is the one goods are handed to, so it is offered the action too.")]
    public void ShouldOfferTheActionToAnEmptyForceSelectedWithACargoCarryingOne()
    {
        ForceActionAvailability? result = _strategy.Evaluate(
            ContextWithTileMate(Force(), Force(unitInstanceId: 6, carriedWeightRaw: 1_000), tileMateIsSelected: true));

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.IsEnabled, Is.True);
    }

    [Test, Description("Movement carried over from an earlier turn leaves a Force above its allowance, which still reads as a full turn — the gate cannot tell carry-over from an unmoved Force, and must not refuse both.")]
    public void ShouldOfferTheActionToAForceCarryingMoreThanAFullAllowance()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(campaignMovementRemaining: _FULL_CAMPAIGN_MOVEMENT + 500), Berries()));

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.IsEnabled, Is.True);
    }

    #endregion

    #region Blocked

    [Test, Description("The wounded carry nothing, so a Force of nothing but casualties is told why rather than quietly taking zero.")]
    public void ShouldBlockTheActionWhenNoIndividualIsHealthy()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(healthyCount: 0), Berries()));

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.IsEnabled, Is.False);
            Assert.That(result.DisabledReasons, Has.Exactly(1).Items);
            Assert.That(result.DisabledReasons.Single(), Does.Contain("no healthy individuals").And.Contain("Warrior"),
                "The reason should name the Force it is about, so it still reads correctly with several Forces selected.");
        }
    }

    [Test, Description("Managing cargo costs a whole turn, so a Force even one movement point down has already gone somewhere this turn.")]
    public void ShouldBlockTheActionWhenAnyMovementHasAlreadyBeenSpent()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(campaignMovementRemaining: _FULL_CAMPAIGN_MOVEMENT - 1), Berries()));

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.IsEnabled, Is.False);
            Assert.That(result.DisabledReasons.Single(), Does.Contain("already moved this turn"));
        }
    }

    [Test, Description("Every failing condition is reported at once, so fixing one problem does not simply reveal the next.")]
    public void ShouldReportEveryFailingConditionTogether()
    {
        ForceActionAvailability? result = _strategy.Evaluate(Context(Force(healthyCount: 0, campaignMovementRemaining: 0), Berries()));

        Assert.That(result, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.IsEnabled, Is.False);
            Assert.That(result.DisabledReasons, Has.Exactly(2).Items);
            Assert.That(result.DisabledReasons, Has.One.Contains("no healthy individuals"));
            Assert.That(result.DisabledReasons, Has.One.Contains("already moved this turn"));
        }
    }

    #endregion
}
