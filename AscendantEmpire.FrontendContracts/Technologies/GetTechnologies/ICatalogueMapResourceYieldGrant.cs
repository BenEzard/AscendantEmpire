using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.FrontendContracts.Technologies.GetTechnologies;

/// <summary>
/// One bonus a technology grants to what a Settlement's harvest of a MapResourceType can give.
/// </summary>
public interface ICatalogueMapResourceYieldGrant
{
    int MapResourceTypeId { get; }

    string MapResourceTypeDisplayName { get; }

    /// <summary>
    /// The Biome the bonus applies on, or null for every Biome.
    /// </summary>
    BiomeType? BiomeTypeId { get; }

    /// <summary>
    /// The Geography the bonus applies on, or null for every Geography.
    /// </summary>
    CampaignMapGeographyType? CampaignMapGeographyTypeId { get; }

    /// <summary>
    /// Raw and scaled: a ten point bonus reads back as <c>100</c>.
    /// </summary>
    int MaximumBonus { get; }
}
