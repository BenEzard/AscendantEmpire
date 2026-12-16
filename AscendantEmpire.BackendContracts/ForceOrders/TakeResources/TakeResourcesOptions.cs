namespace AscendantEmpire.BackendContracts.ForceOrders.TakeResources;

/// <summary>
/// What the take-resources dialog opens with, as the handler returns it.
/// </summary>
public record TakeResourcesOptions
{
    public required IReadOnlyCollection<TakeResourcesTileAsset> TileAssets { get; init; }
    public required IReadOnlyCollection<TakeResourcesForceState> Forces { get; init; }

    /// <summary>Whether what the selection drops here goes into the player's own Settlement's store before the ground.</summary>
    public required bool DropsIntoSettlement { get; init; }
}

/// <summary>
/// A quantity of one Asset the dialog can move, as the handler returns it.
/// </summary>
/// <remarks>Carries the Asset's weight alongside its quantity, because the dialog turns a Force's free capacity into a count of units itself.</remarks>
public record TakeResourcesAssetStack
{
    public required int AssetId { get; init; }
    public required string AssetDisplayName { get; init; }
    public required string IconPath { get; init; }
    public required int Quantity { get; init; }
    public required decimal CarryingWeight { get; init; }
}

/// <summary>
/// One Asset lying on the tile, pooled across every MapResource there that yields it.
/// </summary>
public record TakeResourcesTileAsset : TakeResourcesAssetStack
{
    public required bool IsEstimate { get; init; }
}

/// <summary>
/// One selected Force as the dialog opens on it, as the handler returns it.
/// </summary>
public record TakeResourcesForceState
{
    public required int UnitInstanceId { get; init; }
    public required string DisplayName { get; init; }
    public required int UnitTemplateId { get; init; }
    public required int HealthyCount { get; init; }
    public required int InjuredCount { get; init; }
    public required int InitialStrength { get; init; }
    public required decimal CampaignMovementRemaining { get; init; }
    public required decimal CampaignMovementPoints { get; init; }
    public required decimal TurnRemaining { get; init; }
    public required decimal CarryingCapacity { get; init; }

    public required decimal CarryingCapacityPerIndividual { get; init; }
    public required IReadOnlyCollection<TakeResourcesAssetStack> Carrying { get; init; }
}
