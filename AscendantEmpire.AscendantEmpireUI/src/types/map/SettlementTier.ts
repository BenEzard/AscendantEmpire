/** How far up the settlement ladder a settlement sits, by C# SettlementTier member name. */
export type SettlementTier = "Camp" | "Village" | "Hamlet" | "Town" | "City" | "MajorCity";

/** What the player reads for each tier, which differs from the member name only where that name runs two words together. */
export const SETTLEMENT_TIER_LABELS: Record<SettlementTier, string> = {
  Camp: "Camp",
  Village: "Village",
  Hamlet: "Hamlet",
  Town: "Town",
  City: "City",
  MajorCity: "Major City",
};
