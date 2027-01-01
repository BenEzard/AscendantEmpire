// API service for splitting a force: the payoff behind the Split Force toolbar action.
//
// The game and player come from the game token, so nothing player-scoped is sent — and neither is the tile, because the groups
// stand where the force already stood.

import { http } from "@/api/http";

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

/** Split a force into the given forces. A refusal's message is written for the player. */
export async function splitFormations(request: SplitFormationsRequest): Promise<void> {
  await http.post("/force-orders/split-formations", request);
}
