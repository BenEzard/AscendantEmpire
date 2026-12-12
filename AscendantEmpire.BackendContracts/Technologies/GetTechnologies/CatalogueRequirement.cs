using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

namespace AscendantEmpire.BackendContracts.Technologies.GetTechnologies;

/// <summary>
/// Something a Player must have done in the world before a technology becomes available.
/// </summary>
public record CatalogueRequirement
{
    public required TechnologyRequirementKind Kind { get; init; }

    public required int RequiredCount { get; init; }

    /// <summary>
    /// Only what stands on this biome counts, or null for any.
    /// </summary>
    public BiomeType? BiomeTypeId { get; init; }

    /// <summary>
    /// Only what stands on this geography counts, or null for any.
    /// </summary>
    public CampaignMapGeographyType? CampaignMapGeographyTypeId { get; init; }
}
