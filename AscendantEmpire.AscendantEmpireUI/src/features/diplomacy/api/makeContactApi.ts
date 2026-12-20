// API service for introducing the player to peoples they have not met.

import { http } from "@/api/http";

export interface MakeContactRequest {
  unitInstanceIds: readonly number[];
  /** Whether to meet only the peoples sharing the forces' tile, rather than everybody in reach. */
  onlyOnSharedTile: boolean;
}

/** Who the player was introduced to (mirrors IMakeContactResult). */
export interface MakeContactResult {
  introducedPlayerIds: number[];
}

/** Make contact with the given forces. Who is met isn't sent: the server works out who is in reach. */
export async function makeContact(request: MakeContactRequest): Promise<MakeContactResult> {
  const { data } = await http.post<MakeContactResult>("/force-orders/make-contact", request);

  return data;
}
