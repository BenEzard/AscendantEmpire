using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Domain.Entities.Technologies;

/// <summary>
/// One officer rank level a Technology unlocks when it is discovered, for one movement domain.
/// </summary>
/// <remarks>
/// Authored catalogue data, the same in every game. A Player's <c>PlayerOfficerRank.IsUnlocked</c> is derived from their discovered set crossed with this table, so
/// correcting a grant and re-seeding fixes a game that has already unlocked the level, without a repair script.
/// </remarks>
public class TechnologyOfficerRankGrant
{
    /// <summary>
    /// The Technology whose discovery unlocks this rank level.
    /// </summary>
    public int TechnologyId { get; set; }

    /// <summary>
    /// The movement domain whose rank ladder gains the level.
    /// </summary>
    public DomainType MovementDomain { get; set; }

    /// <summary>
    /// The rank level on that domain's ladder that becomes available.
    /// </summary>
    public int Level { get; set; }

    public Technology Technology { get; set; } = null!;
}
