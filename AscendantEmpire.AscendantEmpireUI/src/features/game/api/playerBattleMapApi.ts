import { http } from "@/api/http";
import type { BattleMapBiomeType } from "@/types/map/BattleMapBiome";
import type { BiomeType } from "@/types/map/Biome";
import type { MoveDirection } from "./forceMovementApi";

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

/** One of the player's own Units on the map, or a piece of a divided one. Its `id` is only for this battle. */
export interface OwnBattleMapUnit extends BattleMapUnit {
  /** The Unit itself, the same for each of its pieces. */
  unitInstanceId: number;
  /** The Command the Unit belongs to, or null when it stands alone. */
  commandId: number | null;
  /** Which group of its divided Command or Unit it is in, or null when it is with the part that was not separated. */
  battleGroupNumber: number | null;
}

/** One of the player's Units, or a piece of a divided one, that is in the battle but not on the map yet. Its size and troops are the piece's own. */
export interface UndeployedUnit {
  /** The id of the Unit or piece in this battle. */
  id: number;
  /** The Unit itself, the same for each of its pieces. */
  unitInstanceId: number;
  deploymentArea: BattleDeploymentArea;
  commandId: number | null;
  /** The player's own name for its Command, or null when it has none. */
  commandName: string | null;
  /** Which group of its divided Command or Unit it is in, or null when it is with the part that was not separated. */
  battleGroupNumber: number | null;
  unitTemplateId: number;
  healthyTroops: number;
  injuredTroops: number;
  initialStrength: number;
}

/** One of the player's Commands or lone Units, with what it can see. The groups it is divided into share this view. */
export interface BattleMapObserver {
  recordType: "Unit" | "Command";
  /** The Command's id, or the lone Unit's own. */
  id: number;
  watchedTiles: BattleMapPosition[];
  enemies: BattleMapUnit[];
}

export interface PlayerBattleMap {
  /** The open Battle the player is fighting here, or null when there is none. */
  battleId: number | null;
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

/** One group of a Force, deployed separately from the rest. */
export interface BattleGroup {
  pieces: { unitInstanceId: number; size: number }[];
}

/** Divide everything a Force has waiting to be deployed into groups. One group puts it back together. */
export async function setBattleGroups(groups: BattleGroup[]): Promise<void> {
  await http.put("/force-orders/battle-groups", { groups });
}

/** Everything waiting in one group, by its ids in this battle, and the tile it goes onto. */
export interface Deployment extends BattleMapPosition {
  battleUnitIds: number[];
}

/** Put a group onto the battle map, for good. */
export async function deployForce(deployment: Deployment): Promise<void> {
  await http.post("/force-orders/deploy", deployment);
}

/** One tile's move for the whole group that a Unit or piece on the battle map stands in. */
export interface BattleStep {
  /** The id of the Unit or piece in this battle. */
  battleUnitId: number;
  direction: MoveDirection;
}

/** Step a group onto a neighbouring tile of the battle map. */
export async function stepBattleForce(step: BattleStep): Promise<void> {
  await http.post("/force-orders/battle-step", step);
}

/** What a Unit of the given Sight would see from a battle tile. Served only in Development. */
export async function getBattleMapVision(params: BattleMapVisionParams, signal?: AbortSignal): Promise<BattleMapVision> {
  const { data } = await http.get<BattleMapVision>("/dev/battle-map-vision", { params, signal });

  return data;
}
