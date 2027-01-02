using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;

namespace AscendantEmpire.Tests.Features.ForceOrders.ContextActions;

/// <summary>
/// Pure unit tests for <see cref="MovementModeStrategy"/>.
/// </summary>
[TestFixture]
internal class MovementModeStrategyTests
{
    [Test, Description("Every Force has a mode, so the action is always shown, and only a battle blocks it. Spent movement does not.")]
    public void ShouldOfferTheActionUnlessTheForceIsInBattle([Values] bool isInBattle, [Values(1_000, 0, -500)] long movementRemaining)
    {
        var force = new ForceActionForce
        {
            UnitInstanceId = 5,
            PlayerId = 1,
            CampaignMapTileId = 112,
            CommandId = 7,
            DisplayName = "Warrior",
            HealthyCount = 50,
            InjuredCount = 0,
            CampaignMovementRemaining = movementRemaining,
            CampaignMovementPoints = 1_000,
            Organisation = null,
            CapabilityTagCodes = [],
            TileIsWater = false,
            TileGeographyIsTraversable = true,
            TileGeographyName = "Flat",
            IsInBattle = isInBattle
        };

        ForceActionAvailability? result = new MovementModeStrategy().Evaluate(
            new ForceActionContext { SelectedForce = force, OtherForcesOnTile = [], TakeableMapResourcesOnTile = [], TileAssetsOnTile = [] });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result?.IsEnabled, Is.EqualTo(!isInBattle));
            Assert.That(result?.DisabledReasons, isInBattle ? Is.Not.Empty : Is.Empty);
        }
    }
}
