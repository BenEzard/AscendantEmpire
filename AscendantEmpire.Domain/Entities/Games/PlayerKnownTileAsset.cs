namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// A Player's memory of one <see cref="TileAsset"/> pile, as they last saw it.
/// </summary>
/// <remarks>
/// <para>
/// A snapshot, not a log: every time the Player sees a tile live, their rows for that tile are replaced by what is really there, so a pile taken away clears
/// from memory on the next look. Out of sight the Player is shown these rows, which may be stale.
/// </para>
/// <para>
/// No navigation properties, the same as <see cref="PlayerKnownMapResource"/>.
/// </para>
/// </remarks>
public class PlayerKnownTileAsset
{
    public int Id { get; set; }

    public int GameId { get; set; }

    /// <summary>
    /// The Player who remembers the pile.
    /// </summary>
    public int PlayerId { get; set; }

    /// <summary>
    /// The world-map tile the pile was seen on.
    /// </summary>
    public int CampaignMapId { get; set; }

    public int AssetId { get; set; }

    /// <summary>
    /// How much the Player last saw, raw fixed-point and always a whole number of units.
    /// </summary>
    public long Quantity { get; set; }
}
