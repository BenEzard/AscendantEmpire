namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// That a Player has spotted an enemy Force, and when.
/// </summary>
/// <remarks>
/// <para>
/// Hiding is the default: an enemy Force in a Player's Sight is shown only while a row here says that Player has spotted it. A Force is a Command, or a Unit in
/// no Command, so exactly one of <see cref="UnitInstanceId"/> and <see cref="CommandId"/> is set. A Unit inside a Command is spotted exactly when its
/// Command is. See "Detection" in <c>docs/design/campaign-map/vision.md</c>.
/// </para>
/// <para>
/// One row per Player rather than per coalition, so shared vision needs no reference to an alliance that may later break: a roll made for a coalition writes
/// the same row for each member. Rows are added by the start-of-Round reconcile and by a step, and removed by the start-of-Round reconcile once the Force has
/// left every Sight of that Player, or once that Player is in no coalition.
/// </para>
/// <para>
/// The Force ids are plain columns with no foreign key, like <c>PlayerKnownForce.UnitInstanceId</c>: a Force starved, worn down or absorbed during end-of-Turn
/// processing is deleted before the sighting reports run, and those reports still need to know who had spotted it. A deleted Force is in nobody's Sight, so
/// the next start-of-Round reconcile removes its rows.
/// </para>
/// <para>
/// The spot time orders by Round, then the start-of-Round roll before any Turn, then Turn, then sequence; which of two Forces was spotted first is decided by
/// that order.
/// </para>
/// </remarks>
public class PlayerSpottedForce
{
    public long Id { get; set; }

    public int GameId { get; set; }

    /// <summary>
    /// The Player who has spotted the Force.
    /// </summary>
    public int PlayerId { get; set; }

    /// <summary>
    /// The spotted Force when it is a Unit in no Command.
    /// </summary>
    public int? UnitInstanceId { get; set; }

    /// <summary>
    /// The spotted Force when it is a Command.
    /// </summary>
    public int? CommandId { get; set; }

    public int SpottedAtRound { get; set; }

    /// <summary>
    /// The Turn the Force was spotted in, or null when the start-of-Round roll spotted it, which happens outside any Turn.
    /// </summary>
    public int? SpottedOnPlayerTurnId { get; set; }

    /// <summary>
    /// The Turn's sequence at the moment of spotting, or 0 for the start-of-Round roll.
    /// </summary>
    public int SpottedAtTurnSequence { get; set; }

    /// <summary>
    /// The Round the Player last chose what to do about this Force on a shared tile, or null while they have not been asked or have not answered.
    /// </summary>
    /// <remarks>
    /// Kept here so an answer lasts exactly as long as the spotting does: a Force that leaves Sight and is spotted again gets a new row, and the Player is asked again.
    /// </remarks>
    public int? AnsweredAtRound { get; set; }
}
