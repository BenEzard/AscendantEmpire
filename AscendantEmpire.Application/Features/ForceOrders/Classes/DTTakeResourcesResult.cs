using AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

namespace AscendantEmpire.Application.Features.ForceOrders.Classes;

/// <inheritdoc cref="ITakeResourcesResult"/>
public class DTTakeResourcesResult : ITakeResourcesResult
{
    public int XCoord { get; set; }

    public int YCoord { get; set; }

    public IReadOnlyCollection<ITakeResourcesForceOutcome> Forces { get; set; } = [];

    public IReadOnlyCollection<ITakeResourcesResourceOutcome> Resources { get; set; } = [];

    public IReadOnlyCollection<ITakeResourcesAssetLine> Dropped { get; set; } = [];

    public IReadOnlyCollection<ITakeResourcesAssetLine> Banked { get; set; } = [];

    public IReadOnlyCollection<ITakeResourcesAssetLine> Returned { get; set; } = [];
}

/// <inheritdoc cref="ITakeResourcesForceOutcome"/>
public class DTTakeResourcesForceOutcome : ITakeResourcesForceOutcome
{
    public int UnitInstanceId { get; set; }

    public required string DisplayName { get; set; }

    public bool SpentTurn { get; set; }

    public IReadOnlyCollection<ITakeResourcesAssetLine> Gained { get; set; } = [];

    public IReadOnlyCollection<ITakeResourcesAssetLine> GaveAway { get; set; } = [];

    public IReadOnlyCollection<ITakeResourcesAssetLine> Shortfall { get; set; } = [];
}

/// <inheritdoc cref="ITakeResourcesResourceOutcome"/>
public class DTTakeResourcesResourceOutcome : ITakeResourcesResourceOutcome
{
    public int MapResourceInstanceId { get; set; }

    public required string DisplayName { get; set; }

    public int UnitsTaken { get; set; }

    public bool IsExhausted { get; set; }
}
