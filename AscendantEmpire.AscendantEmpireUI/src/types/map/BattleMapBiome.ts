/**
 * The detailed ground cover of a Battle Map tile — the C# `BattleMapBiomeType` enum's member names, which the API sends instead of numbers. The plain members
 * share their names with `BiomeType`; the rest are sub-biomes scattered over them, the rivers, Ford, a crossable stretch of river, and Stream.
 */
export type BattleMapBiomeType =
  | "Unknown"
  | "Coastal"
  | "Ocean"
  | "Desert"
  | "Arid"
  | "Ice"
  | "Tundra"
  | "Grassland"
  | "Forest"
  | "Jungle"
  | "Woodland"
  | "Void"
  | "Beach"
  | "RockyShore"
  | "SaltMarsh"
  | "Shallows"
  | "Reef"
  | "Mangrove"
  | "DuneSea"
  | "SaltFlat"
  | "Wadi"
  | "Oasis"
  | "Scrub"
  | "DeepSnow"
  | "CrevasseField"
  | "Bog"
  | "TallGrass"
  | "Marsh"
  | "Thicket"
  | "Clearing"
  | "WaterBody"
  | "Ford"
  | "Stream"
  | "MediumRiver"
  | "MajorRiver";

/** One row of the Battle Map Biome catalogue: how a tile of that biome is drawn. */
export type BattleMapBiome = {
  battleMapBiomeType: BattleMapBiomeType;
  name: string;
  mapEditorHtmlColor: string;
  /** The texture drawn over the fill, e.g. "Reeds"; null for a plain fill. */
  mapEditorIcon: string | null;
};
