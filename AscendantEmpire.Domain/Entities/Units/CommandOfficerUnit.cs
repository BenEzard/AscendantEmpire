namespace AscendantEmpire.Domain.Entities.Units;

/// <summary>
/// How many of a Unit's troops a <see cref="CommandOfficer"/> leads directly.
/// </summary>
/// <remarks>
/// An officer can lead parts of several Units, and a Unit can be shared by several officers.
/// </remarks>
public class CommandOfficerUnit
{
    public int CommandOfficerId { get; set; }

    public int UnitInstanceId { get; set; }

    /// <summary>
    /// Counted at full strength, so losses do not change it.
    /// </summary>
    public int Troops { get; set; }

    public CommandOfficer CommandOfficer { get; set; } = null!;
    public UnitInstance UnitInstance { get; set; } = null!;
}
