using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.BackendContracts.Military.SaveOfficerRanks;

/// <summary>
/// One officer rank level in a bulk save (PUT) of the calling player's rank ladders. Each row must match a
/// stored (domain, level); its title and in-use flag are updated, a blank title keeps the stored one, and the in-use levels must stay contiguous from level 1.
/// </summary>
public record SaveOfficerRankDto
{
    public required DomainType MovementDomain { get; init; }

    /// <summary>1-based seniority level (1..<see cref="Domain.Entities.Military.PlayerOfficerRank.MAX_LEVEL"/>).</summary>
    public required int Level { get; init; }

    /// <summary>The domain-specific title. Required when <see cref="InUse"/>; a blank title on an unused level leaves the stored one alone.</summary>
    public required string Title { get; init; }

    public required bool InUse { get; init; }
}
