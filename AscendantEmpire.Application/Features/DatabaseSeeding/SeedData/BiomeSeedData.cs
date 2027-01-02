using AscendantEmpire.BackendContracts.Biomes;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// The initial <c>map.CampaignBiomes</c> values applied by the database seed.
/// </summary>
/// <remarks>
/// <para>
/// Transcribed from <c>Assets/Documentation/Installation scripts/CampaignMapBiomes.json</c>.
/// </para>
/// <para>
/// The <c>Base*Value</c> figures are the plain whole numbers exactly as a user enters them in the biome
/// editor. The upsert handler scales them by 1,000 (via <c>ScaledResourceValue.ToRaw</c>) when it writes
/// the row, so they must NOT be pre-scaled here.
/// </para>
/// <para>
/// <c>LabourRequirement</c> is set here and nowhere else: the Biome editor leaves it alone. The figures are placeholders, tuned so a village of 100 fully works two
/// or three Grassland tiles.
/// </para>
/// </remarks>
internal static class BiomeSeedData
{
    /// <summary>
    /// Builds the campaign map biome rows to seed.
    /// </summary>
    public static IReadOnlyCollection<AddOrUpdateCampaignMapBiomeDto> Build()
    {
        return
        [
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Unknown,
                Name = "Unknown",
                LabourRequirement = 40,
                MovementCost = 1m,
                DoesBlockSight = true,
                IsWater = false,
                IsTraversable = true,
                RegenerationPercent = null,
                IsPaintableOnCampaignMap = false,
                MapEditorHtmlColor = "#c9c9cf",
                CanBeElevated = true,
                // Not paintable, so every resource value must stay null (enforced by the biome validator).
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Coastal,
                Name = "Coastal",
                LabourRequirement = 30,
                MovementCost = 1m,
                DoesBlockSight = false,
                IsWater = true,
                IsTraversable = true,
                RegenerationPercent = 0.25m,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#0c92eb",
                CanBeElevated = false,
                BaseFishValue = 10,
                BaseBoneValue = 10,
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Ocean,
                Name = "Ocean",
                LabourRequirement = 40,
                MovementCost = 1m,
                DoesBlockSight = false,
                IsWater = true,
                IsTraversable = true,
                RegenerationPercent = 0.25m,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#063ea9",
                CanBeElevated = false,
                // 0, not null: technologies open the ocean, and no modifier can raise a null base.
                BaseFishValue = 0,
                BaseBoneValue = 2,
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Desert,
                Name = "Desert",
                LabourRequirement = 20,
                MovementCost = 1.1m,
                DoesBlockSight = false,
                IsWater = false,
                IsTraversable = true,
                RegenerationPercent = 0.1m,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#fee414",
                CanBeElevated = true,
                BaseForageValue = 7,
                BaseHuntValue = 7,
                BaseRiverFishValue = 15,
                BaseBoneValue = 1,
                BaseWoodValue = 0,
                BaseStoneValue = 2,
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Arid,
                Name = "Arid",
                LabourRequirement = 30,
                MovementCost = 1m,
                DoesBlockSight = false,
                IsWater = false,
                IsTraversable = true,
                RegenerationPercent = 0.15m,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#fcfda4",
                CanBeElevated = true,
                BaseForageValue = 10,
                BaseHuntValue = 15,
                BaseRiverFishValue = 15,
                BaseFodderValue = 20,
                BaseBoneValue = 2,
                BaseWoodValue = 3,
                BaseStoneValue = 5,
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Ice,
                Name = "Ice",
                LabourRequirement = 20,
                MovementCost = 1.2m,
                DoesBlockSight = false,
                IsWater = false,
                IsTraversable = true,
                RegenerationPercent = 0.05m,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#fdf4ea",
                CanBeElevated = true,
                BaseForageValue = 7,
                BaseHuntValue = 7,
                BaseRiverFishValue = 8,
                BaseBoneValue = 0,
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Tundra,
                Name = "Tundra",
                LabourRequirement = 30,
                MovementCost = 1.2m,
                DoesBlockSight = false,
                IsWater = false,
                IsTraversable = true,
                RegenerationPercent = 0.15m,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#66bfda",
                CanBeElevated = true,
                BaseForageValue = 10,
                BaseHuntValue = 15,
                BaseRiverFishValue = 11,
                BaseFodderValue = 10,
                BaseBoneValue = 2,
                BaseWoodValue = 3,
                BaseStoneValue = 2,
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Grassland,
                Name = "Grassland",
                LabourRequirement = 40,
                MovementCost = 1m,
                DoesBlockSight = false,
                IsWater = false,
                IsTraversable = true,
                RegenerationPercent = 0.25m,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#98c760",
                CanBeElevated = true,
                BaseForageValue = 40,
                BaseHuntValue = 10,
                BaseRiverFishValue = 15,
                BaseFodderValue = 100,
                BaseBoneValue = 4,
                BaseWoodValue = 4,
                BaseStoneValue = 4,
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Forest,
                Name = "Forest",
                LabourRequirement = 50,
                MovementCost = 2m,
                DoesBlockSight = true,
                IsWater = false,
                IsTraversable = true,
                RegenerationPercent = 0.3m,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#066114",
                CanBeElevated = true,
                BaseForageValue = 50,
                BaseHuntValue = 10,
                BaseRiverFishValue = 15,
                BaseFodderValue = 20,
                BaseBoneValue = 3,
                BaseWoodValue = 10,
                BaseStoneValue = 2,
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Jungle,
                Name = "Jungle",
                LabourRequirement = 60,
                MovementCost = 3m,
                DoesBlockSight = true,
                IsWater = false,
                IsTraversable = true,
                RegenerationPercent = 0.5m,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#098f57",
                CanBeElevated = true,
                BaseForageValue = 40,
                BaseHuntValue = 25,
                BaseRiverFishValue = 23,
                BaseFodderValue = 30,
                BaseBoneValue = 3,
                BaseWoodValue = 3,
                BaseStoneValue = 1,
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Woodland,
                Name = "Woodland",
                LabourRequirement = 45,
                MovementCost = 1.5m,
                DoesBlockSight = false,
                IsWater = false,
                IsTraversable = true,
                RegenerationPercent = 0.25m,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#806b51",
                CanBeElevated = true,
                BaseForageValue = 40,
                BaseHuntValue = 15,
                BaseRiverFishValue = 15,
                BaseFodderValue = 40,
                BaseBoneValue = 3,
                BaseWoodValue = 8,
                BaseStoneValue = 5,
            },
            new AddOrUpdateCampaignMapBiomeDto
            {
                BiomeType = BiomeType.Void,
                Name = "Void",
                LabourRequirement = 40,
                MovementCost = 99m,
                DoesBlockSight = true,
                IsWater = false,
                IsTraversable = false,
                // No sustenance values, so nothing regrows and the Regeneration Percent must be empty.
                RegenerationPercent = null,
                IsPaintableOnCampaignMap = true,
                MapEditorHtmlColor = "#000000",
                CanBeElevated = true,
                // Impassable void carries no harvestable resources.
            },
        ];
    }
}
