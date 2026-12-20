import { useMutation, useQueryClient } from "@tanstack/react-query";
import { answerEncounter } from "../api/encountersApi";
import { openEncountersKey } from "./useOpenEncounters";

/** Leaves the enemies on a tile alone, by its id. Nothing on the map changes, so only the encounters are read again. */
export function useAnswerEncounterMutation(gameId: number | undefined, playerId: number | undefined) {
  const queryClient = useQueryClient();

  return useMutation<void, unknown, number>({
    mutationFn: (campaignMapTileId) => answerEncounter(campaignMapTileId),
    // Returned so the order stays pending until the list has been read again, whichever way it went.
    onSettled: () => queryClient.invalidateQueries({ queryKey: openEncountersKey(gameId, playerId) }),
  });
}
