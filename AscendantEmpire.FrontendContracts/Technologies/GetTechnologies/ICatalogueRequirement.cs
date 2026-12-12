using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

namespace AscendantEmpire.FrontendContracts.Technologies.GetTechnologies;

/// <summary>
/// Something a Player must have done in the world before a technology becomes available.
/// </summary>
public interface ICatalogueRequirement
{
    TechnologyRequirementKind Kind { get; }

    int RequiredCount { get; }

    /// <summary>
    /// Only what stands on this biome counts, or null for any.
    /// </summary>
    BiomeType? BiomeTypeId { get; }

    /// <summary>
    /// Only what stands on this geography counts, or null for any.
    /// </summary>
    CampaignMapGeographyType? CampaignMapGeographyTypeId { get; }
}
