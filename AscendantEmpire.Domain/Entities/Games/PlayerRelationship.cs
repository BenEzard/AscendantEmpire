namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// What one Player's people are to another's, seen from the first Player's side.
/// </summary>
/// <remarks>
/// <para>
/// One row per ordered pair, written unmet during game setup. A missing row also reads as not met, and first contact creates it, so a Game set up before this table existed needs no backfill.
/// </para>
/// <para>
/// Today it records only the introduction. See <c>docs/design/foreign-relations.md</c> for what is expected to hang off it.
/// </para>
/// </remarks>
public class PlayerRelationship
{
    public int PlayerId { get; set; }

    public int OtherPlayerId { get; set; }

    public int GameId { get; set; }

    /// <summary>
    /// The Round the two Players were introduced in, or null while they have not met.
    /// </summary>
    /// <remarks>
    /// A concurrency token, so of two simultaneous introductions only one can save, and its experience is paid once.
    /// </remarks>
    public int? FirstContactRound { get; set; }
}
