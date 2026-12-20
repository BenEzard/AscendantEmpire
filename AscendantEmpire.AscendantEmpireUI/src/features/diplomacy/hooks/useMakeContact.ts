import { useMutation, useQueryClient } from "@tanstack/react-query";
import { currentCampaignTurnKey } from "@/features/game/hooks/useCurrentCampaignTurn";
import { gamePlayersKey } from "@/features/game/hooks/useGamePlayers";
import { playerResearchKey } from "@/features/game/hooks/usePlayerResearch";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { makeContact, type MakeContactRequest, type MakeContactResult } from "../api/makeContactApi";
import { openEncountersKey } from "./useOpenEncounters";

/** Introduces the player to whoever is in reach, and refreshes everything that names a people or depends on having met them. */
export function useMakeContactMutation(
  gameId: number | undefined,
  playerId: number | undefined,
  opts?: { onSuccess?: (result: MakeContactResult) => void; onError?: (error: unknown) => void },
) {
  const queryClient = useQueryClient();

  return useMutation<MakeContactResult, unknown, MakeContactRequest>({
    mutationFn: (request) => makeContact(request),
    onSuccess: (result) => {
      queryClient.invalidateQueries({ queryKey: gamePlayersKey(gameId, playerId) });
      queryClient.invalidateQueries({ queryKey: currentCampaignTurnKey(gameId) });
      queryClient.invalidateQueries({ queryKey: playerCampaignTilesKey(gameId, playerId) });
      queryClient.invalidateQueries({ queryKey: playerResearchKey(gameId, playerId) });
      queryClient.invalidateQueries({ queryKey: ["forceContextActions"] });

      opts?.onSuccess?.(result);

      // Returned so the order stays pending until the answered encounter has left the list.
      return queryClient.invalidateQueries({ queryKey: openEncountersKey(gameId, playerId) });
    },
    onError: (error) => {
      // A refusal usually means they have moved off, so whatever offered the contact is stale.
      queryClient.invalidateQueries({ queryKey: ["forceContextActions"] });

      opts?.onError?.(error);

      return queryClient.invalidateQueries({ queryKey: openEncountersKey(gameId, playerId) });
    },
  });
}
