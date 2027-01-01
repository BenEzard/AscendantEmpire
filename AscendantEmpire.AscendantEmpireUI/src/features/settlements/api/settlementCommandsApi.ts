import { http } from "@/api/http";

/** One Unit of a Command the player has asked to recruit. */
export interface UnitToRecruit {
  unitTemplateId: number;
  troops: number;
}

/** The Command a settlement has just recruited. */
export interface RecruitedCommand {
  /** What the player sees it called, such as "Spearman Command" or "Settler". */
  forceName: string;
}

/** Recruits a Command of these Units in one of the player's settlements: all of them, or none if any is refused. The game and player come from the game token. */
export async function recruitCommand(settlementId: number, units: readonly UnitToRecruit[]): Promise<RecruitedCommand> {
  const { data } = await http.post<RecruitedCommand>(`/settlements/${settlementId}/commands`, { units });
  return data;
}
