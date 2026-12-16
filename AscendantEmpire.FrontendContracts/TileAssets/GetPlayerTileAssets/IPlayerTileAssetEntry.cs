namespace AscendantEmpire.FrontendContracts.TileAssets.GetPlayerTileAssets;

/// <summary>
/// One pile of one Asset on one tile.
/// </summary>
public interface IPlayerTileAssetEntry
{
    int X { get; }

    int Y { get; }

    /// <summary>
    /// The Asset the pile is of, described in <see cref="IPlayerTileAssets.Assets"/>.
    /// </summary>
    int AssetId { get; }

    /// <summary>
    /// Whole units. Live for an observed tile, remembered for any other.
    /// </summary>
    int Quantity { get; }

    /// <summary>
    /// Whether the tile is in the Player's sight now, and so whether <see cref="Quantity"/> is what is there rather than what was.
    /// </summary>
    bool IsObserved { get; }
}
