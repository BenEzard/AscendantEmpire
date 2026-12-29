using AscendantEmpire.BackendContracts.BattleMapBiomes;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// The initial <c>map.BattleMapBiomes</c> values applied by the database seed.
/// </summary>
/// <remarks>
/// The plain rows reuse the campaign biome colours; a sub-biome's colour is a tint of its family's, and its icon carries the distinction. Colours and icon
/// names are placeholders until rendering exists. See BM-12 for the design.
/// </remarks>
internal static class BattleMapBiomeSeedData
{
    /// <summary>
    /// Builds the battle map biome rows to seed.
    /// </summary>
    public static IReadOnlyCollection<UpsertBattleMapBiomeDto> Build()
    {
        return
        [
            Row(BattleMapBiomeType.Unknown, "Unknown", "#c9c9cf"),
            Row(BattleMapBiomeType.Coastal, "Coastal", "#0c92eb"),
            Row(BattleMapBiomeType.Ocean, "Ocean", "#063ea9"),
            Row(BattleMapBiomeType.Desert, "Desert", "#fee414"),
            Row(BattleMapBiomeType.Arid, "Arid", "#fcfda4"),
            Row(BattleMapBiomeType.Ice, "Ice", "#fdf4ea"),
            Row(BattleMapBiomeType.Tundra, "Tundra", "#66bfda"),
            Row(BattleMapBiomeType.Grassland, "Grassland", "#98c760"),
            Row(BattleMapBiomeType.Forest, "Forest", "#066114"),
            Row(BattleMapBiomeType.Jungle, "Jungle", "#098f57"),
            Row(BattleMapBiomeType.Woodland, "Woodland", "#806b51"),
            Row(BattleMapBiomeType.Void, "Void", "#000000"),

            Row(BattleMapBiomeType.Beach, "Beach", "#f3e3a6", "Sand"),
            Row(BattleMapBiomeType.RockyShore, "Rocky Shore", "#a9a39a", "Rock"),
            Row(BattleMapBiomeType.SaltMarsh, "Salt Marsh", "#7fa77a", "Reeds"),
            Row(BattleMapBiomeType.Shallows, "Shallows", "#4fb3f0", "Ripple"),
            Row(BattleMapBiomeType.Reef, "Reef", "#2fc4c4", "Reef"),
            Row(BattleMapBiomeType.Mangrove, "Mangrove", "#2e6b4f", "Roots"),
            Row(BattleMapBiomeType.DuneSea, "Dune Sea", "#f2cf3c", "Dunes"),
            Row(BattleMapBiomeType.SaltFlat, "Salt Flat", "#f7f4e6", "Salt"),
            Row(BattleMapBiomeType.Wadi, "Wadi", "#d8b65a", "Channel"),
            Row(BattleMapBiomeType.Oasis, "Oasis", "#6fc28a", "Oasis"),
            Row(BattleMapBiomeType.Scrub, "Scrub", "#c9c77a", "Hatch"),
            Row(BattleMapBiomeType.DeepSnow, "Deep Snow", "#ffffff", "Snow"),
            Row(BattleMapBiomeType.CrevasseField, "Crevasse Field", "#bcd9ea", "Crevasse"),
            Row(BattleMapBiomeType.Bog, "Bog", "#5a7f6e", "Mud"),
            Row(BattleMapBiomeType.TallGrass, "Tall Grass", "#7fb04a", "Grass"),
            Row(BattleMapBiomeType.Marsh, "Marsh", "#6f9a6a", "Reeds"),
            Row(BattleMapBiomeType.Thicket, "Thicket", "#6b5a40", "Hatch"),
            Row(BattleMapBiomeType.Clearing, "Clearing", "#a7cf78"),
            Row(BattleMapBiomeType.WaterBody, "Water Body", "#3f8fd6", "Water"),
            Row(BattleMapBiomeType.Ford, "Ford", "#7fb6d9", "Ford"),
            Row(BattleMapBiomeType.Stream, "Stream", "#5aa9e6", "Stream"),
            Row(BattleMapBiomeType.MediumRiver, "Medium River", "#0c92eb"),
            Row(BattleMapBiomeType.MajorRiver, "Major River", "#063ea9"),
        ];
    }

    private static UpsertBattleMapBiomeDto Row(BattleMapBiomeType type, string name, string colour, string? icon = null)
    {
        return new UpsertBattleMapBiomeDto { BattleMapBiomeType = type, Name = name, MapEditorHtmlColor = colour, MapEditorIcon = icon };
    }
}
