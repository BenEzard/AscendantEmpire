import { http } from "@/api/http";
import type { AssetGradeName } from "@/features/game/api/playerAssetsApi";

/** How much of one asset a settlement's harvest put into store, round by round. */
export interface SettlementAssetInput {
  assetId: number;
  displayName: string;
  iconPath: string;
  assetGrade: AssetGradeName;
  /** The whole amount stored in each of `roundNumbers`, in the same order. */
  quantities: number[];
}

export interface SettlementAssetInputs {
  settlementId: number;
  /** Oldest first and without gaps, ending with the current round. */
  roundNumbers: number[];
  /** Largest total first. */
  assets: SettlementAssetInput[];
}

/** What one of the player's settlements has harvested into store lately. The game and player come from the game token. */
export async function getSettlementAssetInputs(settlementId: number): Promise<SettlementAssetInputs> {
  const { data } = await http.get<SettlementAssetInputs>(`/settlements/${settlementId}/asset-inputs`);

  return data;
}
