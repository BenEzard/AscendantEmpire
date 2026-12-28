import { http } from "@/api/http";
import type { BattleMapBiomeType } from "@/types/map/BattleMapBiome";
import type { BiomeType } from "@/types/map/Biome";

export interface BattleMapPosition {
  x: number;
  y: number;
}

/** Everything but the position is null until the player has explored the tile. */
export interface PlayerBattleMapTile extends BattleMapPosition {
  biomeTypeId: BiomeType | null;
  battleMapBiomeTypeId: BattleMapBiomeType | null;
  altitudeLevel: number | null;
  hasTree: boolean | null;
}

export interface BattleMapUnit extends BattleMapPosition {
  id: number;
  ownerPlayerId: number;
  unitTemplateId: number;
  healthyTroops: number;
  injuredTroops: number;
  initialStrength: number;
}

export type BattleDeploymentArea = "North" | "East" | "South" | "West" | "Centre";

export interface OwnBattleMapUnit extends BattleMapUnit {
  /** The Command the Unit belongs to, or null when it stands alone. */
  commandId: number | null;
  /** Which group of its divided Command it is in, or null when it is with the rest of the Command. */
  battleGroupNumber: number | null;
}

/** One of the player's Units that is in the battle but not on the map yet. */
export interface UndeployedUnit {
  id: number;
  deploymentArea: BattleDeploymentArea;
  commandId: number | null;
  /** The player's own name for its Command, or null when it has none. */
  commandName: string | null;
  /** Which group of its divided Command it is in, or null when it is with the rest of the Command. */
  battleGroupNumber: number | null;
  unitTemplateId: number;
  healthyTroops: number;
  injuredTroops: number;
  initialStrength: number;
}

/** One of the player's lone Units, or one group of a Command, with what it alone can see. */
export interface BattleMapObserver {
  recordType: "Unit" | "Command";
  id: number;
  battleGroupNumber: number | null;
  watchedTiles: BattleMapPosition[];
  enemies: BattleMapUnit[];
}

export interface PlayerBattleMap {
  size: number;
  tiles: PlayerBattleMapTile[];
  observers: BattleMapObserver[];
  units: OwnBattleMapUnit[];
  undeployedUnits: UndeployedUnit[];
}

export interface BattleMapVisionTile extends BattleMapPosition {
  biomeTypeId: BiomeType;
  battleMapBiomeTypeId: BattleMapBiomeType;
  altitudeLevel: number;
  hasTree: boolean;
  isWatched: boolean;
}

export interface BattleMapVision {
  size: number;
  range: number;
  tiles: BattleMapVisionTile[];
}

export interface BattleMapVisionParams extends BattleMapPosition {
  battleX: number;
  battleY: number;
  sight: number;
}

/** The battle map of a campaign tile, as far as the player knows it. The server reads the game and player from the token. */
export async function getPlayerBattleMap(x: number, y: number, signal?: AbortSignal): Promise<PlayerBattleMap> {
  const { data } = await http.get<PlayerBattleMap>(`/campaign-map/player/tiles/${x}/${y}/battle-map`, { signal });

  return data;
}

/** The campaign tiles whose battle map the player can open. */
export async function getPlayerBattleMapTiles(): Promise<BattleMapPosition[]> {
  const { data } = await http.get<{ tiles: BattleMapPosition[] }>("/campaign-map/player/battle-maps");

  return data.tiles;
}

/** Divide a Command's undeployed Units into groups, each given as its Unit ids. One group puts the Command back together. */
export async function setBattleGroups(groups: number[][]): Promise<void> {
  await http.put("/force-orders/battle-groups", { groups });
}

/** What a Unit of the given Sight would see from a battle tile. Served only in Development. */
export async function getBattleMapVision(params: BattleMapVisionParams, signal?: AbortSignal): Promise<BattleMapVision> {
  const { data } = await http.get<BattleMapVision>("/dev/battle-map-vision", { params, signal });

  return data;
}
