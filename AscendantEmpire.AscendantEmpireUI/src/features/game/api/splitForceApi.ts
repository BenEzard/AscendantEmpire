// API service for splitting a force: the payoff behind the Split Force toolbar action.
//
// The game and player come from the game token, so nothing player-scoped is sent — and neither is the tile, because the groups
// stand where the force already stood.

import { http } from "@/api/http";
import type { OfficerRank } from "@/features/game/advisors/military/militaryApi";

/** A unit, or a part cut from one. */
export interface SplitFormationsPiece {
  unitInstanceId: number;
  /** Its full size: a share of a commissioned unit's initial strength, or of the troops an unled unit has left. */
  size: number;
  /** Whether this is the part the existing unit becomes. Exactly one piece of each unit is. */
  keepsOriginal: boolean;
}

/** One of the forces to produce. */
export interface SplitFormationsGroup {
  pieces: SplitFormationsPiece[];
}

export interface SplitFormationsRequest {
  /** Every unit of the force being split. */
  unitInstanceIds: number[];
  groups: SplitFormationsGroup[];
}

/** An officer of a Command, with the rank they hold even where the player has stopped using it. */
export interface SplitOfficer extends Pick<OfficerRank, "movementDomain" | "level" | "title" | "maxSoldiers"> {
  id: number;
  /** Null for the commander. */
  superiorOfficerId: number | null;
  /** The troops led directly, and not through a junior, at full strength. */
  units: { unitInstanceId: number; troops: number }[];
}

/** The officers of one of the player's own Commands. Empty when all of its units are unled. */
export async function getSplitOfficers(commandId: number): Promise<SplitOfficer[]> {
  const { data } = await http.get<{ officers: SplitOfficer[] }>("/force-orders/actions/split-force/officers", { params: { commandId } });
  return data.officers;
}

/** Split a force into the given forces. A refusal's message is written for the player. */
export async function splitFormations(request: SplitFormationsRequest): Promise<void> {
  await http.post("/force-orders/split-formations", request);
}
