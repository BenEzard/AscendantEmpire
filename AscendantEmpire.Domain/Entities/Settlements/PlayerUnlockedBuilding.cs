using AscendantEmpire.Domain.Entities.Games;

namespace AscendantEmpire.Domain.Entities.Settlements;

/// <summary>
/// Records that a Player has unlocked a kind of <see cref="Building"/>, and when it stops being available to them.
/// </summary>
/// <remarks>
/// On the same terms as <see cref="Assets.PlayerUnlockedAsset"/>: no row means it was never unlocked. Rows come from a new game's starter set; no Technology grants one yet.
/// </remarks>
public class PlayerUnlockedBuilding
{
    public int PlayerId { get; set; }

    public int BuildingId { get; set; }

    public int UnlockedOnRound { get; set; }

    /// <summary>
    /// The Round on which it stops being available, or <see langword="null"/> while it is not scheduled to.
    /// </summary>
    /// <remarks>May be in the future, in which case the building is still available until that Round.</remarks>
    public int? ObsoleteOnRound { get; set; }

    public Player Player { get; set; } = null!;

    public Building Building { get; set; } = null!;
}
