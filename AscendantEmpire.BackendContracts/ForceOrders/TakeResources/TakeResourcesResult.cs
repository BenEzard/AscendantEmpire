namespace AscendantEmpire.BackendContracts.ForceOrders.TakeResources;

/// <summary>
/// What a take-resources order produced, as the handler returns it.
/// </summary>
public record TakeResourcesResult
{
    public required int XCoord { get; init; }
    public required int YCoord { get; init; }
    public required IReadOnlyCollection<TakeResourcesForceOutcome> Forces { get; init; }
    public required IReadOnlyCollection<TakeResourcesResourceOutcome> Resources { get; init; }
    public required IReadOnlyCollection<TakeResourcesAssetLine> Dropped { get; init; }
    public required IReadOnlyCollection<TakeResourcesAssetLine> Banked { get; init; }
    public required IReadOnlyCollection<TakeResourcesAssetLine> Returned { get; init; }
}

/// <summary>
/// What one Force in a take-resources order came away with, as the handler returns it.
/// </summary>
public record TakeResourcesForceOutcome
{
    public required int UnitInstanceId { get; init; }
    public required string DisplayName { get; init; }
    public required bool SpentTurn { get; init; }
    public required IReadOnlyCollection<TakeResourcesAssetLine> Gained { get; init; }
    public required IReadOnlyCollection<TakeResourcesAssetLine> GaveAway { get; init; }
    public required IReadOnlyCollection<TakeResourcesAssetLine> Shortfall { get; init; }
}

/// <summary>
/// One MapResource the order charged, as the handler returns it.
/// </summary>
public record TakeResourcesResourceOutcome
{
    public required int MapResourceInstanceId { get; init; }
    public required string DisplayName { get; init; }
    public required int UnitsTaken { get; init; }
    public required bool IsExhausted { get; init; }
}
