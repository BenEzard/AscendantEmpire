using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Biomes;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests;

/// <summary>
/// Biome rows as the real <c>BiomeSeedData</c> writes them, for tests that upsert the real technology catalogue.
/// </summary>
/// <remarks>
/// The upsert rejects a yield grant naming a biome with no base for its resource, so a test upserting <c>TechnologySeedData</c> needs every biome the catalogue's
/// biome skills name. Built straight from the seed data, so a biome skill added for a new biome is covered without touching any test.
/// </remarks>
internal static class SeededBiomes
{
    /// <summary>
    /// One biome's row, with its bases scaled as the upsert handler would store them.
    /// </summary>
    public static CampaignBiome Build(BiomeType biomeType)
    {
        return ToEntity(BiomeSeedData.Build().Single(biome => biome.BiomeType == biomeType));
    }

    /// <summary>
    /// Every seeded biome except those named, for a test that authors its own figures for the biomes it asserts on.
    /// </summary>
    public static IEnumerable<CampaignBiome> BuildAllExcept(params BiomeType[] excluded)
    {
        return BiomeSeedData.Build().Where(biome => !excluded.Contains(biome.BiomeType)).Select(ToEntity);
    }

    private static CampaignBiome ToEntity(AddOrUpdateCampaignMapBiomeDto seeded)
    {
        return new CampaignBiome
        {
            BiomeTypeId = seeded.BiomeType,
            Name = seeded.Name,
            MovementCost = seeded.MovementCost,
            DoesBlockSight = seeded.DoesBlockSight,
            IsWater = seeded.IsWater,
            IsTraversable = seeded.IsTraversable,
            RegenerationPercent = seeded.RegenerationPercent,
            LabourRequirement = seeded.LabourRequirement ?? AddOrUpdateCampaignMapBiomeDto.DEFAULT_LABOUR_REQUIREMENT,
            IsPaintableOnCampaignMap = seeded.IsPaintableOnCampaignMap,
            MapEditorHtmlColor = seeded.MapEditorHtmlColor,
            CanBeElevated = seeded.CanBeElevated,
            BaseForageValue = ToRaw(seeded.BaseForageValue),
            BaseHuntValue = ToRaw(seeded.BaseHuntValue),
            BaseFishValue = ToRaw(seeded.BaseFishValue),
            BaseRiverFishValue = ToRaw(seeded.BaseRiverFishValue),
            BaseFodderValue = ToRaw(seeded.BaseFodderValue),
            BaseBoneValue = ToRaw(seeded.BaseBoneValue),
            BaseWoodValue = ToRaw(seeded.BaseWoodValue),
            BaseStoneValue = ToRaw(seeded.BaseStoneValue)
        };
    }

    private static long? ToRaw(int? wholeValue)
    {
        return wholeValue is null ? null : ScaledAmount.FromWhole(wholeValue.Value).RawValue;
    }
}
