import { useQuery } from "@tanstack/react-query";
import { getSettlementPopulation, type SettlementPopulation } from "@/features/settlements/api/settlementPopulationApi";

export const settlementPopulationKey = (gameId: number | undefined, playerId: number | undefined, settlementId: number | null) =>
  ["settlementPopulation", gameId, playerId, settlementId] as const;

/** A settlement's latest births and arrivals, for the Settlement Manager's Population page. Scoped by game and player so a new game never reads the last one's. */
export function useSettlementPopulationQuery(gameId: number | undefined, playerId: number | undefined, settlementId: number | null, enabled: boolean) {
  return useQuery<SettlementPopulation, Error>({
    queryKey: settlementPopulationKey(gameId, playerId, settlementId),
    enabled: enabled && gameId != null && playerId != null && settlementId != null,
    queryFn: () => getSettlementPopulation(settlementId!),
    // Every round adds a row, so the page is read afresh each time it opens.
    staleTime: 0,
  });
}
