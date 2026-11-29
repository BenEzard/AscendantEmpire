namespace AscendantEmpire.BackendContracts.MapResources.GetPlayerMapResources;

/// <summary>
/// How much of one Asset a Distribution holds on a tile, as the Player who can see it is told.
/// </summary>
/// <remarks>
/// Names its Asset by id alone, the same rule <see cref="PlayerMapResourceEntry"/> follows for its type: what the Asset is called and what to draw for it is
/// in <see cref="PlayerMapResources.Assets"/>, once per Asset rather than once per tile it grows on.
/// </remarks>
public record PlayerMapResourceAssetAmount
{
    /// <summary>
    /// Which Asset this is, resolved through <see cref="PlayerMapResources.Assets"/>.
    /// </summary>
    public required int AssetId { get; init; }

    /// <summary>
    /// What this Player is shown in place of the true amount, in whole units.
    /// </summary>
    /// <remarks>
    /// An estimate, never the truth, and it may be a fraction of a unit. Whether so small a figure is worth drawing is the client's decision.
    /// </remarks>
    public required decimal EstimatedAmount { get; init; }
}
