import { useQuery } from "@tanstack/react-query";
import { getSettlementBuildings, type SettlementBuildings } from "@/features/settlements/api/settlementBuildingsApi";

export const settlementBuildingsKey = (gameId: number | undefined, playerId: number | undefined, settlementId: number | null) =>
  ["settlementBuildings", gameId, playerId, settlementId] as const;

/** A settlement's buildings, for the Settlement Manager's Buildings page. Scoped by game and player so a new game never reads the last one's. */
export function useSettlementBuildingsQuery(gameId: number | undefined, playerId: number | undefined, settlementId: number | null, enabled: boolean) {
  return useQuery<SettlementBuildings, Error>({
    queryKey: settlementBuildingsKey(gameId, playerId, settlementId),
    enabled: enabled && gameId != null && playerId != null && settlementId != null,
    queryFn: () => getSettlementBuildings(settlementId!),
  });
}
