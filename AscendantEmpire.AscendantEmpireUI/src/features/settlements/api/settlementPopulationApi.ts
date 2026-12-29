import { http } from "@/api/http";

/** The new people a settlement gained at the end of one round. */
export interface SettlementPopulationRound {
  roundNumber: number;
  /** The people born there. */
  births: number;
  /** The people who joined from outside. */
  arrivals: number;
}

export interface SettlementPopulation {
  settlementId: number;
  /** The latest recorded rounds, newest first. Empty until the settlement's first meal. */
  rounds: SettlementPopulationRound[];
}

/** How one of the player's settlements has grown lately. The game and player come from the game token. */
export async function getSettlementPopulation(settlementId: number): Promise<SettlementPopulation> {
  const { data } = await http.get<SettlementPopulation>(`/settlements/${settlementId}/population`);

  return data;
}
