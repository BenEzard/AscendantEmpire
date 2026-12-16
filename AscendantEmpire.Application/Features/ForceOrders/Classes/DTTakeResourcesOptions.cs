using AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

namespace AscendantEmpire.Application.Features.ForceOrders.Classes;

/// <inheritdoc cref="ITakeResourcesOptions"/>
public class DTTakeResourcesOptions : ITakeResourcesOptions
{
    public IReadOnlyCollection<ITakeResourcesTileAsset> TileAssets { get; set; } = [];

    public IReadOnlyCollection<ITakeResourcesForceState> Forces { get; set; } = [];

    public bool DropsIntoSettlement { get; set; }
}

/// <inheritdoc cref="ITakeResourcesAssetStack"/>
public class DTTakeResourcesAssetStack : ITakeResourcesAssetStack
{
    public int AssetId { get; set; }

    public required string AssetDisplayName { get; set; }

    public required string IconPath { get; set; }

    public int Quantity { get; set; }

    public decimal CarryingWeight { get; set; }
}

/// <inheritdoc cref="ITakeResourcesTileAsset"/>
public class DTTakeResourcesTileAsset : DTTakeResourcesAssetStack, ITakeResourcesTileAsset
{
    public bool IsEstimate { get; set; }
}

/// <inheritdoc cref="ITakeResourcesForceState"/>
public class DTTakeResourcesForceState : ITakeResourcesForceState
{
    public int UnitInstanceId { get; set; }

    public required string DisplayName { get; set; }

    public int UnitTemplateId { get; set; }

    public int HealthyCount { get; set; }

    public int InjuredCount { get; set; }

    public int InitialStrength { get; set; }

    public decimal CampaignMovementRemaining { get; set; }

    public decimal CampaignMovementPoints { get; set; }

    public decimal TurnRemaining { get; set; }

    public decimal CarryingCapacity { get; set; }

    public decimal CarryingCapacityPerIndividual { get; set; }

    public IReadOnlyCollection<ITakeResourcesAssetStack> Carrying { get; set; } = [];
}
