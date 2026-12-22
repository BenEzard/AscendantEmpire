using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// What the landscape needs to know about one campaign tile: its terrain, and the river edges it owns.
/// </summary>
internal readonly record struct CampaignLandscapeTile(BiomeType Biome, CampaignMapGeographyType Geography, RiverWidth SouthRiver, RiverWidth EastRiver)
{
    /// <summary>
    /// The tile's geography, or the water its biome implies when it is stored as Flat, as untouched sea is on a blank map.
    /// </summary>
    internal CampaignMapGeographyType EffectiveGeography => (Geography, Biome) switch
    {
        (CampaignMapGeographyType.Flat or CampaignMapGeographyType.Unknown, BiomeType.Ocean) => CampaignMapGeographyType.DeepWater,
        (CampaignMapGeographyType.Flat or CampaignMapGeographyType.Unknown, BiomeType.Coastal) => CampaignMapGeographyType.ShallowWater,
        _ => Geography
    };

    internal bool IsSea => EffectiveGeography is CampaignMapGeographyType.DeepWater or CampaignMapGeographyType.ShallowWater;
}
