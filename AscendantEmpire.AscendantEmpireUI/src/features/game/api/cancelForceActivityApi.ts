// API service for cancelling whatever a force is engaged in, such as building a settlement.

import { http } from "@/api/http";

/** What cancelling left the force with (mirrors ICancelForceActivityResult). */
export interface CancelForceActivityResult {
  unitInstanceId: number;
  /** The movement points the force can still spend this turn. */
  campaignMovementRemaining: number;
  /** What happened, written by the server to be shown as it stands. */
  message: string;
}

/** Cancel the force's current activity. The activity isn't named: the server knows what the force is doing. */
export async function cancelForceActivity(unitInstanceId: number): Promise<CancelForceActivityResult> {
  const { data } = await http.post<CancelForceActivityResult>("/force-orders/cancel-activity", { unitInstanceId });

  return data;
}
