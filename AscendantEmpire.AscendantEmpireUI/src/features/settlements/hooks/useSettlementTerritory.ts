import { useQuery } from "@tanstack/react-query";
import { getSettlementTerritory, type SettlementTerritory } from "@/features/settlements/api/settlementTerritoryApi";

export const settlementTerritoryKey = (gameId: number | undefined, playerId: number | undefined, settlementId: number | null) =>
  ["settlementTerritory", gameId, playerId, settlementId] as const;

/** A settlement's territory and the ring around it, for the Settlement Manager's Territory page. Scoped by game and player so a new game never reads the last one's. */
export function useSettlementTerritoryQuery(gameId: number | undefined, playerId: number | undefined, settlementId: number | null, enabled: boolean) {
  return useQuery<SettlementTerritory, Error>({
    queryKey: settlementTerritoryKey(gameId, playerId, settlementId),
    enabled: enabled && gameId != null && playerId != null && settlementId != null,
    queryFn: () => getSettlementTerritory(settlementId!),
  });
}
