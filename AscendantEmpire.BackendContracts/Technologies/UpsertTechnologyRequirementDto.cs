using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

namespace AscendantEmpire.BackendContracts.Technologies;

/// <summary>
/// Something a Player must have done in the world before a Technology becomes available, as a designer authors it.
/// </summary>
/// <remarks>
/// Every requirement on a Technology must be met, as well as its prerequisites. A Technology may name each combination of kind and filters only once.
/// </remarks>
public record UpsertTechnologyRequirementDto
{
    /// <summary>
    /// What is counted.
    /// </summary>
    public required TechnologyRequirementKind Kind { get; init; }

    /// <summary>
    /// How many are needed. At least one.
    /// </summary>
    public required int RequiredCount { get; init; }

    /// <summary>
    /// Only count what stands on this biome, or null for any.
    /// </summary>
    public BiomeType? BiomeTypeId { get; init; }

    /// <summary>
    /// Only count what stands on this geography, or null for any. Where both filters are set, one tile must match both.
    /// </summary>
    public CampaignMapGeographyType? CampaignMapGeographyTypeId { get; init; }
}
