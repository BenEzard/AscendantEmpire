using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Domain.Entities.Assets;

/// <summary>
/// The ration a Player feeds one kind of the people they hold: one status of one nationality, wherever and since whenever they are held.
/// </summary>
/// <remarks>
/// <para>
/// Keyed like a <see cref="PopulationSegment"/> less its control round, so one setting covers every round's row of that status and nationality, and the
/// rows that appear later. The Player is the holder, which for a segment is its bank's <see cref="AssetBank.PlayerId"/>. Civilians carry the Player's own
/// nationality.
/// </para>
/// <para>
/// <b>No row means a full ration.</b> Rows are written only when the Player saves one.
/// </para>
/// </remarks>
public sealed class PlayerPopulationRation
{
    public int PlayerId { get; set; }

    /// <summary>
    /// The status: Civilians or one of the subjugated statuses.
    /// </summary>
    public int AssetId { get; set; }

    public int NationalityPlayerId { get; set; }

    public Ration Ration { get; set; }

    public Player Player { get; set; } = null!;

    public Asset Asset { get; set; } = null!;

    public Player Nationality { get; set; } = null!;
}
