namespace AscendantEmpire.BackendContracts.MapResources.GetPlayerMapResources;

/// <summary>
/// One MapResource instance on one tile, as the Player who can see it is told about it.
/// </summary>
/// <remarks>
/// Names its type by id alone. What that type is called and what to draw for it is in <see cref="PlayerMapResources.Types"/>, once per type rather than once
/// per tile that holds it.
/// </remarks>
public record PlayerMapResourceEntry
{
    public required int X { get; init; }

    public required int Y { get; init; }

    /// <summary>
    /// Which of the tile's two places the instance takes, so two resources on one tile keep a stable order.
    /// </summary>
    public required byte Slot { get; init; }

    /// <summary>
    /// Which kind of MapResource this is, resolved through <see cref="PlayerMapResources.Types"/>.
    /// </summary>
    public required int MapResourceTypeId { get; init; }

    /// <summary>
    /// Whether one of the Player's Observers can see the tile at this moment.
    /// </summary>
    /// <remarks>
    /// The MapResource is reported either way, because the Player has discovered it. This says only whether <see cref="EstimatedQuantity"/> could come with
    /// it, which is what lets a client draw "seen, but no number given" differently from "watched, and this is how much".
    /// </remarks>
    public required bool IsObserved { get; init; }

    /// <summary>
    /// What this Player is shown in place of the true quantity, in whole units.
    /// </summary>
    /// <remarks>
    /// Descaled here rather than on the wire, as <c>GetTileSustenanceHandler</c> does with its amounts, so no client carries knowledge of
    /// <c>ScaledAmount.Scale</c>.
    /// <para>
    /// Null where there is no number to give: the tile is not observed, a stratified instance holds its quantity in layers the Player must survey, a
    /// Distribution holds its own in <see cref="AssetAmounts"/>, or the type was authored with no fuzzy range. The true quantity is never sent.
    /// </para>
    /// </remarks>
    public required decimal? EstimatedQuantity { get; init; }

    /// <summary>
    /// What a Distribution holds, per Asset, largest first.
    /// </summary>
    /// <remarks>
    /// Empty rather than null wherever there is nothing to report: any other kind of instance, a tile outside live sight, or a type authored with no fuzzy
    /// range.
    /// <para>
    /// Each amount is this Player's estimate and never the truth. Every element of one entry is scaled by the <i>same</i> multiplier, drawn from the instance
    /// rather than the Asset, so the shares a Player reads are the true shares even though the figures are not.
    /// </para>
    /// </remarks>
    public required IReadOnlyCollection<PlayerMapResourceAssetAmount> AssetAmounts { get; init; }
}
