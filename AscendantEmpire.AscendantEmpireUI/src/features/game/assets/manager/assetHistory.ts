import type { PlayerAssetHistory, PlayerAssetHistoryRound, PlayerAssetHistorySettlement } from "@/features/game/api/playerAssetHistoryApi";
import { SETTLEMENT_TIER_LABELS } from "@/types/map/SettlementTier";

/** The current round, and the one before it where that was recorded. */
export function getLatestRounds(history: PlayerAssetHistory | undefined): {
  thisRound: PlayerAssetHistoryRound | undefined;
  lastRound: PlayerAssetHistoryRound | undefined;
} {
  return { thisRound: history?.rounds.at(-1), lastRound: history?.rounds.at(-2) };
}

/** A settlement's name, or its tier and where it stands for one that has none, since a player may hold several camps. */
export function describeSettlement(settlement: PlayerAssetHistorySettlement): string {
  return settlement.name ?? `${SETTLEMENT_TIER_LABELS[settlement.tier]} (${settlement.xCoord}, ${settlement.yCoord})`;
}
