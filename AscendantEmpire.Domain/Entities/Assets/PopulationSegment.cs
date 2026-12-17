using AscendantEmpire.Domain.Entities.Games;

namespace AscendantEmpire.Domain.Entities.Assets;

/// <summary>
/// A group of people held in one <see cref="AssetBank"/>: one status, one nationality, under control since one Round, counted healthy and sick.
/// </summary>
/// <remarks>
/// <para>
/// <b>The status is the catalogue row.</b> <see cref="AssetId"/> names Civilians or one of the subjugated Slaves, Interned or P.o.W., which also supply the name,
/// icon and weight. A parallel status enum would be a second source of truth for what kinds of people exist.
/// </para>
/// <para>
/// <b>The holder is not stored.</b> It is the bank's <see cref="AssetBank.PlayerId"/>, which a conquest already moves. Each person is stored once, by whoever
/// holds them: my Slaves, Interned and P.o.W. held by another Player are that Player's subjugated rows whose <see cref="NationalityPlayerId"/> is me.
/// </para>
/// <para>
/// A subjugated row is never of the holder's own nationality, since nobody can subjugate their own people. Like the null round below, the asset id is data,
/// so the code writing a segment enforces it.
/// </para>
/// <para>
/// Unique on (bank, asset, nationality, control round), so people arriving add to the row matching all four and anything else is a new row. A row whose counts
/// both reach zero is deleted, as an empty balance is.
/// </para>
/// </remarks>
public sealed class PopulationSegment
{
    public int Id { get; set; }

    public int AssetBankId { get; set; }

    public int AssetId { get; set; }

    /// <summary>
    /// The Player whose people these are.
    /// </summary>
    public int NationalityPlayerId { get; set; }

    /// <summary>
    /// The Round the holder took control of these people, or null for civilians.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The start is stored rather than a running count: rounds under control is the current Round minus this, so nothing has to tick every row each Round and
    /// the figure cannot drift. Two captures in different Rounds are therefore two rows, which is what lets each group convert, weary or sour relations on its own clock.
    /// </para>
    /// <para>
    /// Null exactly when the asset is Civilians. That cannot be a check constraint, because the Civilians asset id is catalogue data, so the code writing a segment
    /// enforces it.
    /// </para>
    /// </remarks>
    public int? ControlledSinceRound { get; set; }

    public int HealthyCount { get; set; }

    /// <summary>
    /// The number who are sick: the same measure a Force records as injured, under a settlement's name for it.
    /// </summary>
    public int SickCount { get; set; }

    public AssetBank AssetBank { get; set; } = null!;

    public Asset Asset { get; set; } = null!;

    public Player Nationality { get; set; } = null!;
}
