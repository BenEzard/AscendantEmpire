import { useQuery } from "@tanstack/react-query";
import { getSettlementAssetInputs, type SettlementAssetInputs } from "@/features/settlements/api/settlementAssetInputsApi";

export const settlementAssetInputsKey = (gameId: number | undefined, playerId: number | undefined, settlementId: number | null) =>
  ["settlementAssetInputs", gameId, playerId, settlementId] as const;

/** A settlement's latest harvests by asset, for the Settlement Manager's Stockpile page. Scoped by game and player so a new game never reads the last one's. */
export function useSettlementAssetInputsQuery(gameId: number | undefined, playerId: number | undefined, settlementId: number | null) {
  return useQuery<SettlementAssetInputs, Error>({
    queryKey: settlementAssetInputsKey(gameId, playerId, settlementId),
    enabled: gameId != null && playerId != null && settlementId != null,
    queryFn: () => getSettlementAssetInputs(settlementId!),
    // Every round adds a figure, so the graph is read afresh each time it opens.
    staleTime: 0,
  });
}
