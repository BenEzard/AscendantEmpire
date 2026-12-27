import { http } from "@/api/http";

/** A Unit the player has asked to recruit. */
export interface RecruitUnitOrder {
  unitTemplateId: number;
  troops: number;
}

/** Recruits a Unit in one of the player's settlements. The game and player come from the game token. */
export async function recruitUnit(settlementId: number, order: RecruitUnitOrder): Promise<void> {
  await http.post(`/settlements/${settlementId}/units`, order);
}

/** Recruits a Command of these Units in one of the player's settlements: all of them, or none if any is refused. */
export async function recruitCommand(settlementId: number, units: readonly RecruitUnitOrder[]): Promise<void> {
  await http.post(`/settlements/${settlementId}/commands`, { units });
}
