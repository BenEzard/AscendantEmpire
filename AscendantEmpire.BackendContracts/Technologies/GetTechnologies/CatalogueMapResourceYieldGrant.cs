using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.BackendContracts.Technologies.GetTechnologies;

/// <summary>
/// One bonus a technology grants to what a Settlement's harvest of a MapResourceType can give.
/// </summary>
public record CatalogueMapResourceYieldGrant
{
    public required int MapResourceTypeId { get; init; }

    public required string MapResourceTypeDisplayName { get; init; }

    /// <summary>
    /// The Biome the bonus applies on, or null for every Biome.
    /// </summary>
    public BiomeType? BiomeTypeId { get; init; }

    /// <summary>
    /// The Geography the bonus applies on, or null for every Geography.
    /// </summary>
    public CampaignMapGeographyType? CampaignMapGeographyTypeId { get; init; }

    /// <summary>
    /// Raw and scaled, as <see cref="CatalogueYieldModifierGrant.PercentValue"/> is: a ten point bonus reads back as <c>100</c>.
    /// </summary>
    public required int MaximumBonus { get; init; }
}
