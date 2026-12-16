namespace AscendantEmpire.FrontendContracts.TileAssets.GetPlayerTileAssets;

/// <summary>
/// Every pile of dropped Assets the calling Player knows of, for drawing on the campaign map.
/// </summary>
/// <remarks>
/// <para>
/// Fetched once for the whole map, so drawing a tile is a lookup.
/// </para>
/// <para>
/// A pile is disclosed only to a Player who has watched its tile while it lay there. On a tile in sight now the pile is shown as it is; on any other it is shown
/// as the Player last saw it, which may be gone or grown since. <c>IsObserved</c> says which. Dropping notifies nobody: a pile is found by looking.
/// </para>
/// </remarks>
public interface IPlayerTileAssets
{
    /// <summary>
    /// One entry per pile, ordered by tile and then Asset id.
    /// </summary>
    IReadOnlyCollection<IPlayerTileAssetEntry> Piles { get; }

    /// <summary>
    /// Every Asset named by a pile, once each, ordered by id.
    /// </summary>
    IReadOnlyCollection<IPlayerTileAssetDescription> Assets { get; }
}
