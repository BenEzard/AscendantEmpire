using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.BackendContracts.Technologies;

/// <summary>
/// One bonus a Technology grants to what a Settlement's harvest of a MapResourceType can give, as a designer authors it.
/// </summary>
public record UpsertTechnologyMapResourceYieldGrantDto
{
    public required string MapResourceTypeCode { get; init; }

    /// <summary>
    /// The Biome the bonus applies on, or null for every Biome.
    /// </summary>
    public BiomeType? BiomeTypeId { get; init; }

    /// <summary>
    /// The Geography the bonus applies on, or null for every Geography.
    /// </summary>
    public CampaignMapGeographyType? CampaignMapGeographyTypeId { get; init; }

    /// <summary>
    /// What this adds to the most the harvest can give, in whole percentage points. The harvest rolls up to it, so the average gain is half. Must be above 0.
    /// </summary>
    public required int MaximumBonusPercent { get; init; }
}
