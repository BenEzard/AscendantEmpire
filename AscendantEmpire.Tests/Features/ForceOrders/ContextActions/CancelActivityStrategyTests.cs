using AscendantEmpire.Application.Features.ForceOrders.Activities;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;
using AscendantEmpire.Application.Features.Structures.Services;

using NSubstitute;

namespace AscendantEmpire.Tests.Features.ForceOrders.ContextActions;

/// <summary>
/// Pure unit tests for <see cref="CancelActivityStrategy"/> and the wording of <see cref="SettlementConstructionActivity"/> - no database.
/// </summary>
[TestFixture]
internal class CancelActivityStrategyTests
{
    private CancelActivityStrategy _strategy = null!;

    [SetUp]
    public void SetUp()
    {
        _strategy = new CancelActivityStrategy([new SettlementConstructionActivity(Substitute.For<IStructureLifecycleWriter>())]);
    }

    private static ForceActionContext BuildContext(string? buildingName = null, string? buildingCode = null)
    {
        return new ForceActionContext
        {
            SelectedForce = new ForceActionForce
            {
                UnitInstanceId = 5,
                PlayerId = 1,
                CampaignMapTileId = 112,
                CommandId = 7,
                DisplayName = "Settler",
                HealthyCount = 100,
                InjuredCount = 0,
                CampaignMovementRemaining = 0,
                CampaignMovementPoints = 1_000,
                Organisation = null,
                CapabilityTagCodes = [],
                TileIsWater = false,
                TileGeographyIsTraversable = true,
                TileGeographyName = "Flat",
                IsInBattle = false,
                BuildingStructureName = buildingName,
                BuildingStructureCode = buildingCode
            },
            OtherForcesOnTile = [],
            TakeableMapResourcesOnTile = [],
            TileAssetsOnTile = []
        };
    }

    [Test, Description("A force doing nothing has nothing to cancel, so the button is hidden rather than greyed out.")]
    public void ShouldHideTheActionWhenNoActivityIsUnderway()
    {
        Assert.That(_strategy.Evaluate(BuildContext()), Is.Null);
    }

    [Test, Description("A builder can always cancel, even with no movement left, under the activity's own label.")]
    public void ShouldOfferTheActionUnderTheActivitysLabel()
    {
        ForceActionContext context = BuildContext("Village", "village");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_strategy.Evaluate(context)!.IsEnabled, Is.True);
            Assert.That(_strategy.LabelFor(context), Is.EqualTo("Abandon construction"));
            Assert.That(_strategy.ConfirmationFor(context), Does.StartWith("The village and all the work done on it will be lost"));
        }
    }

    [TestCase("Camp", "camp", true, Description = "A camp's builder may have split off this turn, so the player is warned that it will lose its movement.")]
    [TestCase("Village", "village", false, Description = "A village takes its whole founder, so the split warning would only confuse.")]
    public void ShouldWarnAboutMovementOnlyWhereTheBuilderCanSplitOff(string name, string code, bool expectsWarning)
    {
        string confirmation = _strategy.ConfirmationFor(BuildContext(name, code))!;

        Assert.That(confirmation.Contains("no movement left"), Is.EqualTo(expectsWarning));
    }
}
