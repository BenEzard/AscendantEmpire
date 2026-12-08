using AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

namespace AscendantEmpire.BackendContracts.ForceOrders.TakeResources;

/// <inheritdoc cref="ITakeResourcesDto"/>
public record class TakeResourcesDto : ITakeResourcesDto
{
    /// <inheritdoc cref="ITakeResourcesDto.Forces"/>
    public IReadOnlyCollection<TakeResourcesForcePlanDto> Forces { get; init; } = [];

    IReadOnlyCollection<ITakeResourcesForcePlan> ITakeResourcesDto.Forces => Forces;
}

/// <inheritdoc cref="ITakeResourcesForcePlan"/>
public record class TakeResourcesForcePlanDto : ITakeResourcesForcePlan
{
    public int UnitInstanceId { get; init; }

    /// <inheritdoc cref="ITakeResourcesForcePlan.Carrying"/>
    public IReadOnlyCollection<TakeResourcesPlannedAssetDto> Carrying { get; init; } = [];

    IReadOnlyCollection<ITakeResourcesPlannedAsset> ITakeResourcesForcePlan.Carrying => Carrying;
}

/// <inheritdoc cref="ITakeResourcesPlannedAsset"/>
public record class TakeResourcesPlannedAssetDto : ITakeResourcesPlannedAsset
{
    public int AssetId { get; init; }

    public int Quantity { get; init; }
}
