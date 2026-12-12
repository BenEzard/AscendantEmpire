/**
 * How far along the settlement a force is building has got. Mirrors the C# IForceBuildingProgress.
 *
 * Build points are already on the display scale, and the turn count is worked out by the API.
 */
export type ForceBuildingProgress = {
  structureInstanceId: number;
  // Only the tiers that can be founded, by C# SettlementTier member name.
  tier: "Camp" | "Village";
  buildPointsProgress: number;
  buildPointsRequired: number;
  buildPointsPerTurn: number;
  turnsToComplete: number;
};
