using AscendantEmpire.Domain.Entities.Units;

namespace AscendantEmpire.Domain.Entities.Battles;

/// <summary>
/// One append-only record of a Unit, or a piece of one, taking a step on a battle map.
/// </summary>
/// <remarks>
/// <para>
/// The battle counterpart of <see cref="MovementHistory"/>, whose tiles are campaign tiles. It records what happened whether or not anybody saw it, and
/// <see cref="BattleMovementWitness"/> says who did. It is kept apart from the campaign intelligence feeds, because a distant observer cannot see battle moves.
/// </para>
/// <para>
/// Written only through <c>IBattleMovementWriter</c>. Every Unit that steps together has a row of its own, and those rows share one <see cref="TurnSequence"/>.
/// </para>
/// </remarks>
public class BattleMovementHistory
{
    public long Id { get; set; }

    public int GameId { get; set; }

    public int BattleId { get; set; }

    /// <summary>
    /// The <see cref="BattleUnit"/> that moved, which tells the pieces of a divided Unit apart.
    /// </summary>
    /// <remarks>
    /// Not a foreign key, like <see cref="UnitInstanceId"/> and <see cref="CommandId"/>, so the row outlives what it names.
    /// </remarks>
    public int BattleUnitId { get; set; }

    public int UnitInstanceId { get; set; }

    /// <summary>
    /// The Command the Unit was in when it moved.
    /// </summary>
    /// <remarks>
    /// <c>required</c> because, with no foreign key, the database would accept a forgotten one as 0.
    /// </remarks>
    public required int CommandId { get; set; }

    /// <summary>
    /// Who owned the Unit when it moved.
    /// </summary>
    public int PlayerId { get; set; }

    public int UnitTemplateId { get; set; }

    public int FromBattleMapTileId { get; set; }

    public int ToBattleMapTileId { get; set; }

    /// <summary>
    /// The battle Turn the step was taken in, never a campaign Turn.
    /// </summary>
    public int PlayerTurnId { get; set; }

    /// <summary>
    /// Where the step falls in that Turn. No two steps of a Turn share a sequence.
    /// </summary>
    public int TurnSequence { get; set; }
}
