import { useQuery } from "@tanstack/react-query";
import { getSettlementStockpile, type SettlementHolding } from "@/features/settlements/api/settlementStockpileApi";

export const settlementStockpileKey = (gameId: number | undefined, playerId: number | undefined, settlementId: number | null) =>
  ["settlementStockpile", gameId, playerId, settlementId] as const;

/** What a settlement holds in its own bank, for the Settlement Manager's Stockpile page. Scoped by game and player so a new game never reads the last one's. */
export function useSettlementStockpileQuery(gameId: number | undefined, playerId: number | undefined, settlementId: number | null, enabled: boolean) {
  return useQuery<SettlementHolding[], Error>({
    queryKey: settlementStockpileKey(gameId, playerId, settlementId),
    enabled: enabled && gameId != null && playerId != null && settlementId != null,
    queryFn: () => getSettlementStockpile(settlementId!),
  });
}
