// API service for attacking the enemies that share a tile with the selected forces.

import { http } from "@/api/http";

/** The battle an attack started (mirrors IInitiateBattleResult). */
export interface InitiateBattleResult {
  battleId: number;
  campaignMapTileId: number;
}

/** Attack with the given forces. The enemy isn't named: the server knows who is on the tile. */
export async function initiateBattle(unitInstanceIds: readonly number[]): Promise<InitiateBattleResult> {
  const { data } = await http.post<InitiateBattleResult>("/force-orders/initiate-battle", { unitInstanceIds });

  return data;
}
