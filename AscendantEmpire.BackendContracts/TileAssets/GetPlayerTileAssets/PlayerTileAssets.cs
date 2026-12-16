namespace AscendantEmpire.BackendContracts.TileAssets.GetPlayerTileAssets;

/// <summary>
/// Every pile of dropped Assets the calling Player knows of: live on the tiles they watch, and as they last saw it everywhere else.
/// </summary>
/// <remarks>
/// A pile names its Asset by id; what it is called and what to draw for it is in <see cref="Assets"/> beside it, once each.
/// </remarks>
public record PlayerTileAssets
{
    /// <summary>
    /// One entry per pile, ordered by tile and then Asset id. A tile holding several Assets carries several entries.
    /// </summary>
    public required IReadOnlyCollection<PlayerTileAssetEntry> Piles { get; init; }

    /// <summary>
    /// Every Asset named by a pile, once each, ordered by id.
    /// </summary>
    public required IReadOnlyCollection<PlayerTileAssetDescription> Assets { get; init; }
}

/// <summary>
/// One pile of one Asset on one tile.
/// </summary>
public record PlayerTileAssetEntry
{
    public required int X { get; init; }

    public required int Y { get; init; }

    public required int AssetId { get; init; }

    /// <summary>
    /// Whole units. Live for an observed tile, remembered for any other.
    /// </summary>
    public required int Quantity { get; init; }

    /// <summary>
    /// Whether the tile is in the Player's sight now, and so whether <see cref="Quantity"/> is what is there rather than what was.
    /// </summary>
    public required bool IsObserved { get; init; }
}

/// <summary>
/// What a pile's Asset is called and what to draw for it.
/// </summary>
public record PlayerTileAssetDescription
{
    public required int Id { get; init; }

    public required string DisplayName { get; init; }

    public required string IconPath { get; init; }
}
