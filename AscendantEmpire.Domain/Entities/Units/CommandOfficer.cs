using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Domain.Entities.Units;

/// <summary>
/// One officer in the chain that leads a <see cref="Command"/>.
/// </summary>
/// <remarks>
/// <para>
/// A person, unlike <see cref="PlayerOfficerRank"/>, which is a player's settings for a rank. The title and limit are read from the player's rank of the same domain and level, so a renamed
/// rank renames its officers.
/// </para>
/// <para>The rules are in <c>docs/design/units/military-organisation.md</c>, "Officer".</para>
/// </remarks>
public class CommandOfficer
{
    public int Id { get; set; }

    public int CommandId { get; set; }

    /// <summary>
    /// The officer this one reports to, in the same Command. Null for the commander.
    /// </summary>
    public int? SuperiorOfficerId { get; set; }

    public DomainType MovementDomain { get; set; }

    /// <summary>
    /// The rank held, as in <see cref="PlayerOfficerRank.Level"/>. It stays the same when the player stops using the rank.
    /// </summary>
    public int Level { get; set; }

    public Command Command { get; set; } = null!;
    public CommandOfficer? SuperiorOfficer { get; set; }

    /// <summary>
    /// The troops led directly, and not through a junior officer.
    /// </summary>
    public virtual ICollection<CommandOfficerUnit> Units { get; set; } = [];
}
