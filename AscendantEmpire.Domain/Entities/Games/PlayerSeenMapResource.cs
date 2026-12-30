namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// A Player's memory of one MapResource on a tile, as they last saw it.
/// </summary>
/// <remarks>
/// <para>
/// A snapshot, like <see cref="PlayerKnownTileAsset"/>: each time the Player sees a tile live, their rows for it are brought into line with what is there, so an
/// exhausted MapResource clears from memory on the next look. Out of sight the Player is shown these rows, which may be stale.
/// </para>
/// <para>
/// Names the tile, slot and type rather than the <see cref="MapResourceInstance"/>, because a Player goes on remembering an instance that was deleted out of
/// their sight. What they have discovered is separate, in <see cref="PlayerKnownMapResource"/>.
/// </para>
/// </remarks>
public class PlayerSeenMapResource
{
    public int Id { get; set; }

    public int GameId { get; set; }

    /// <summary>
    /// The Player who remembers the MapResource.
    /// </summary>
    public int PlayerId { get; set; }

    /// <summary>
    /// The world-map tile it was seen on.
    /// </summary>
    public int CampaignMapId { get; set; }

    /// <summary>
    /// Which of the tile's places it took.
    /// </summary>
    public byte Slot { get; set; }

    public int MapResourceTypeId { get; set; }
}
