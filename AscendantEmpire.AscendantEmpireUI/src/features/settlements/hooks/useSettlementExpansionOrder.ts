import { useRef } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  getSettlementExpansionOrder,
  updateSettlementExpansionOrder,
  type ExpansionOrderUpdate,
  type SettlementExpansionOrder,
} from "@/features/settlements/api/settlementExpansionOrderApi";

export const settlementExpansionOrderKey = (gameId: number | undefined, playerId: number | undefined, settlementId: number | null) =>
  ["settlementExpansionOrder", gameId, playerId, settlementId] as const;

/** A settlement's expansion order, for the Territory page's Expansion Plans. Scoped by game and player so a new game never reads the last one's. */
export function useSettlementExpansionOrderQuery(gameId: number | undefined, playerId: number | undefined, settlementId: number | null, enabled: boolean) {
  return useQuery<SettlementExpansionOrder, Error>({
    queryKey: settlementExpansionOrderKey(gameId, playerId, settlementId),
    enabled: enabled && gameId != null && playerId != null && settlementId != null,
    queryFn: () => getSettlementExpansionOrder(settlementId!),
  });
}

interface ExpansionOrderSave {
  update: ExpansionOrderUpdate;
  settlementId: number;
  save: number;
}

/**
 * Saves a settlement's expansion order and puts the saved order in the cache.
 *
 * <remarks>
 * Every choice saves, and `onSettled` is told only of the latest.
 *
 * Saves for one settlement are sent one at a time, in click order, so the server always ends up holding the last click. Only the latest save's
 * answer is written to the cache, and a failed latest save reloads the order, since the screen and the server may then disagree.
 *
 * The settlement is fixed when the save is made, not read when it answers: the page stays mounted while the dialog moves to another settlement.
 * </remarks>
 */
export function useUpdateSettlementExpansionOrder(gameId: number | undefined, playerId: number | undefined, settlementId: number | null) {
  const queryClient = useQueryClient();
  const latestSave = useRef(0);

  const mutation = useMutation<SettlementExpansionOrder, Error, ExpansionOrderSave>({
    scope: { id: `settlementExpansionOrder-${gameId}-${playerId}` },
    mutationFn: ({ update, settlementId: savedSettlementId }) => updateSettlementExpansionOrder(savedSettlementId, update),
    onSuccess: (order, { settlementId: savedSettlementId, save }) => {
      if (save === latestSave.current) {
        queryClient.setQueryData(settlementExpansionOrderKey(gameId, playerId, savedSettlementId), order);
      }
    },
    onError: (_error, { settlementId: savedSettlementId, save }) => {
      if (save === latestSave.current) {
        void queryClient.invalidateQueries({ queryKey: settlementExpansionOrderKey(gameId, playerId, savedSettlementId) });
      }
    },
  });

  function save(update: ExpansionOrderUpdate, options?: { onSettled?: () => void }) {
    if (settlementId == null) {
      return;
    }

    mutation.mutate({ update, settlementId, save: ++latestSave.current }, options);
  }

  return { save, isError: mutation.isError };
}
