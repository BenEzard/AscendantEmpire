using AscendantEmpire.Domain.Entities.Games;

namespace AscendantEmpire.Domain.Entities.Assets;

/// <summary>
/// Records that a Player has unlocked a particular <see cref="AssetMetaCategory"/>, and when it stops being available to them.
/// </summary>
/// <remarks>
/// <para>
/// This is the outer gate on whether the meta-category's icon appears in the game's Assets toolbar group: no row, no icon. Rows are populated by the
/// (future) Technology system - "Construction Materials" appearing once one of its precedent technologies is discovered - and until then by a new game's starter
/// set and the development-only unlock endpoint. Composite primary key on (PlayerId, AssetMetaCategoryId).
/// </para>
/// <para>
/// The categories and groups beneath a meta-category have no unlock rows of their own. They are shown when they hold at least one available Asset and hidden
/// when they do not, so their visibility cannot disagree with their contents. The meta-category follows the same rule once the tree is assembled: a row here
/// makes it eligible, and it is shown only while something visible sits beneath it, so its button never opens an empty panel. The row stays either way, so the
/// icon returns of its own accord once the Player holds something again.
/// </para>
/// <para>
/// <b><see cref="ObsoleteOnRound"/> is future-dated</b>, on the same terms as <see cref="PlayerUnlockedAsset.ObsoleteOnRound"/> - see the remarks there.
/// </para>
/// </remarks>
public class PlayerUnlockedAssetMetaCategory
{
    public int PlayerId { get; set; }

    public int AssetMetaCategoryId { get; set; }

    /// <summary>
    /// The Round on which this meta-category became unlocked for the Player.
    /// </summary>
    public int UnlockedOnRound { get; set; }

    /// <summary>
    /// The Round on which this meta-category stops being available to the Player, or <see langword="null"/> while it is not scheduled to.
    /// </summary>
    public int? ObsoleteOnRound { get; set; }

    public Player Player { get; set; } = null!;

    public AssetMetaCategory MetaCategory { get; set; } = null!;
}
