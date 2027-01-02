// API service for changing how forces travel on the campaign map.

import { http } from "@/api/http";
import type { MovementMode } from "@/types/map/MovementMode";

/** What the picker has to say about Stealth (mirrors IMovementModeOptions). */
export interface MovementModeOptions {
  /** Why Stealth can't be chosen, or null when it can. */
  stealthRefusal: string | null;
  /** Whether Stealth won't hide one of the forces until its next turn. */
  isStealthDelayed: boolean;
}

export interface SetMovementModeRequest {
  /** Naming any unit of a Command changes the whole Command. */
  unitInstanceIds: readonly number[];
  movementMode: MovementMode;
}

export async function getMovementModeOptions(unitInstanceIds: readonly number[]): Promise<MovementModeOptions> {
  // Built by hand for the same reason as in getForceContextActions.
  const query = new URLSearchParams(unitInstanceIds.map((id) => ["id", String(id)])).toString();

  const { data } = await http.get<MovementModeOptions>(`/force-orders/actions/movement-mode/options?${query}`);
  return data;
}

/** Changes every force, or none of them. A refusal's message is written for the player. */
export async function setMovementMode(request: SetMovementModeRequest): Promise<void> {
  await http.put("/force-orders/movement-mode", request);
}
