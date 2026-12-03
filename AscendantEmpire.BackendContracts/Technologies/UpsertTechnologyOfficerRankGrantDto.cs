using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.BackendContracts.Technologies;

/// <summary>
/// One officer rank level a Technology unlocks when it is discovered, as a designer authors it.
/// </summary>
/// <remarks>
/// The domain must be one the game seeds rank ladders for, and the level must lie on that ladder, because a grant naming anything else would be accepted and
/// then unlock nothing: a Player has no rank row for it to write to.
/// </remarks>
public record UpsertTechnologyOfficerRankGrantDto
{
    /// <summary>
    /// The movement domain whose rank ladder gains the level.
    /// </summary>
    public required DomainType MovementDomain { get; init; }

    /// <summary>
    /// The rank level on that domain's ladder that becomes available.
    /// </summary>
    public required int Level { get; init; }
}
