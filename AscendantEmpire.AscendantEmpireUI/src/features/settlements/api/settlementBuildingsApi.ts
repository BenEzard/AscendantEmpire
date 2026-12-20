import { http } from "@/api/http";

/** One building standing in a settlement. Points are on the display scale. */
export interface SettlementBuildingInstance {
  id: number;
  currentBuildPoints: number;
  currentHitPoints: number;
  isAtMaxBuildPoints: boolean;
  isAtMaxHealth: boolean;
}

/** One catalogue building with at least one standing in the settlement. Each upgrade step is a type of its own. */
export interface SettlementBuildingType {
  buildingId: number;
  name: string;
  description: string | null;
  imagePath: string;
  /** The footprint of one building. */
  footprint: number;
  maxBuildPoints: number;
  maxHitPoints: number;
  doesAnUpgradeExist: boolean;
  /** Counts the whole upgrade line, as its limit does, so it can exceed the number of instances. */
  numberInSettlement: number;
  /** Null for no limit. */
  maxNumberInSettlement: number | null;
  numberInGame: number;
  /** Null for no limit. */
  maxNumberInGame: number | null;
  instances: SettlementBuildingInstance[];
}

export interface SettlementBuildings {
  settlementId: number;
  maxFootprint: number;
  currentFootprint: number;
  buildings: SettlementBuildingType[];
}

/** The buildings standing in one of the player's settlements. The game and player come from the game token. */
export async function getSettlementBuildings(settlementId: number): Promise<SettlementBuildings> {
  const { data } = await http.get<SettlementBuildings>(`/settlements/${settlementId}/buildings`);

  return data;
}
