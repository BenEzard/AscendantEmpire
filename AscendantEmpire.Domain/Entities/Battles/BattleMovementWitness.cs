namespace AscendantEmpire.Domain.Entities.Battles;

/// <summary>
/// That a Player saw a step recorded in <see cref="BattleMovementHistory"/>.
/// </summary>
/// <remarks>
/// <para>
/// One row per step for each Player who saw either end of it, however many Units took the step, so a Command is reported once. The Turn and its sequence identify the step.
/// </para>
/// <para>
/// Worked out as the step is made. Later, the Player's Forces may have moved or died, and trees may have been felled.
/// </para>
/// </remarks>
public class BattleMovementWitness
{
    public int PlayerTurnId { get; set; }

    public int TurnSequence { get; set; }

    /// <summary>
    /// The Player who saw it, never the one who moved.
    /// </summary>
    public int PlayerId { get; set; }

    public int GameId { get; set; }

    /// <summary>
    /// Whether they were watching the tile the step left.
    /// </summary>
    public bool SawFrom { get; set; }

    /// <summary>
    /// Whether they were watching the tile the step entered.
    /// </summary>
    public bool SawTo { get; set; }
}
