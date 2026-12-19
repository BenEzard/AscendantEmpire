import { http } from "@/api/http";
import type { SettlementTier } from "@/types/map/SettlementTier";

/**
 * What happened to one asset in one round, and how much was held as it ended.
 *
 * The current round has not ended, so its totals are what is held now and `used` is what has been used so far.
 */
export type PlayerAssetHistoryRound = {
  roundNumber: number;
  /** The whole amount produced, including `lost`. */
  produced: number;
  /** The part of `produced` no store had room for. */
  lost: number;
  /** What reached the stores: `produced` less `lost`. */
  added: number;
  used: number;
  /** Everything held, strategic reserves included. */
  grandTotal: number;
  totalWithoutReserves: number;
};

export type PlayerAssetHistorySettlement = {
  settlementId: number;
  /** Null for a tier that is not named. */
  name: string | null;
  tier: SettlementTier;
  xCoord: number;
  yCoord: number;
  producedThisRound: number;
  lostThisRound: number;
  /** Null when last round was not recorded. */
  producedLastRound: number | null;
};

export type PlayerAssetHistory = {
  assetId: number;
  currentRoundNumber: number;
  /** Oldest first, without gaps, ending with the current round. */
  rounds: PlayerAssetHistoryRound[];
  /** Every settlement that produced the asset this round or last, the largest producer this round first. */
  settlements: PlayerAssetHistorySettlement[];
};

/**
 * How the signed-in player's stock of one asset has moved. The API reads game and player from the game token.
 *
 * @param rounds The most rounds to report, the current one included. Left out, the server decides.
 */
export async function getPlayerAssetHistory(assetId: number, rounds?: number): Promise<PlayerAssetHistory> {
  const { data } = await http.get<PlayerAssetHistory>(`/player/assets/${assetId}/history`, { params: { rounds } });

  return data;
}
