namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// A pile of one Asset lying loose on a campaign tile, left there by a Force and free for any Force to pick up.
/// </summary>
/// <remarks>
/// <para>
/// The truth, which no Player is shown directly: what a Player sees is live sight of this row or their own <see cref="PlayerKnownTileAsset"/> snapshot of it.
/// Nobody owns a pile and who dropped it is not recorded, which is why it is not an <c>AssetBank</c>: a bank always belongs to a Player.
/// </para>
/// <para>
/// One row per tile and Asset, so a second drop of the same Asset tops this row up. Whole units only, enforced by a check constraint.
/// </para>
/// <para>
/// No navigation properties, the same as <see cref="PlayerKnownMapResource"/>.
/// </para>
/// </remarks>
public class TileAsset
{
    public int Id { get; set; }

    public int GameId { get; set; }

    /// <summary>
    /// The world-map tile the pile lies on.
    /// </summary>
    public int CampaignMapId { get; set; }

    public int AssetId { get; set; }

    /// <summary>
    /// How much lies here, raw fixed-point and always a whole number of units.
    /// </summary>
    public long Quantity { get; set; }

    /// <summary>
    /// The Round of the latest drop onto this pile, which is what its expiry is measured from.
    /// </summary>
    /// <remarks>Reset by every top-up, so a pile someone keeps adding to does not expire.</remarks>
    public int DroppedOnRound { get; set; }
}
