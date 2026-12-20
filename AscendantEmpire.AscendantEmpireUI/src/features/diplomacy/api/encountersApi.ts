// API service for enemies discovered on a tile the player's own forces are standing on.

import { http } from "@/api/http";

/** The API's `EncounterOption` member names. */
export type EncounterOption = "MakeContact" | "Attack" | "RemainHidden" | "LeaveBe";

/** One tile shared with an enemy the player has spotted and not yet decided about (mirrors IEncounter). */
export interface Encounter {
  campaignMapTileId: number;
  xCoord: number;
  yCoord: number;
  /** The player's forces on the tile, all of which can make contact. */
  ownUnitInstanceIds: number[];
  /** Those that can attack, which leaves out any that is building. Empty means Attack cannot be taken. */
  attackingUnitInstanceIds: number[];
  /** Whose forces were spotted. An id missing from the players list belongs to a people not met. */
  enemyPlayerIds: number[];
  isSpottedByEnemy: boolean;
  /** What the player may choose, in the order to show it. */
  options: EncounterOption[];
}

/** Every encounter waiting on the player. Empty outside their own turn. */
export async function getOpenEncounters(): Promise<Encounter[]> {
  const { data } = await http.get<Encounter[]>("/force-orders/encounters");

  return data;
}

/** Decides to stay put beside the enemies on a tile, whether hidden or in plain sight. */
export async function answerEncounter(campaignMapTileId: number): Promise<void> {
  await http.post("/force-orders/encounters/answer", { campaignMapTileId });
}
