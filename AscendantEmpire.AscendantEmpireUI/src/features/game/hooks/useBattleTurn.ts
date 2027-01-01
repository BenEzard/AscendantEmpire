import { useEffect, useRef } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ApiError } from "@/api/http";
import { getCurrentBattleTurn, postEndBattleTurn, type CurrentBattleTurn, type EndBattleTurnOutcome } from "@/features/game/api/turnApi";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { campaignPossibleActionsKey } from "./useCampaignPossibleActions";
import { PLAYER_BATTLE_MAP_KEY_PREFIX } from "./usePlayerBattleMap";

const CURRENT_BATTLE_TURN_KEY_PREFIX = ["currentBattleTurn"] as const;

/** Tells one turn of a Battle from another. */
export const battleTurnKey = ({ roundNumber, playerId }: CurrentBattleTurn) => `${roundNumber}-${playerId}`;

/**
 * Whose turn it is on a Battle, refreshing the battle and campaign maps whenever that changes.
 *
 * Read when the map opens and when the window regains focus, and deliberately not polled. `turn` is null when the Battle is over or not one the player is fighting,
 * which the server answers with a 404, so that is not reported as an error.
 */
export function useBattleTurn(gameId: number | undefined, playerId: number | undefined, battleId: number | null) {
  const queryClient = useQueryClient();

  const query = useQuery<CurrentBattleTurn, Error>({
    queryKey: [...CURRENT_BATTLE_TURN_KEY_PREFIX, gameId, playerId, battleId],
    enabled: battleId != null,
    staleTime: 0,
    gcTime: 0,
    retry: false,
    refetchOnWindowFocus: "always",
    queryFn: () => getCurrentBattleTurn(battleId!),
  });

  const isOver = query.error instanceof ApiError && query.error.status === 404;
  const turn = isOver ? null : (query.data ?? null);
  const turnKey = turn && battleTurnKey(turn);
  const previousTurnKey = useRef<string | null>(null);

  useEffect(() => {
    if (previousTurnKey.current != null && previousTurnKey.current !== turnKey) {
      queryClient.invalidateQueries({ queryKey: PLAYER_BATTLE_MAP_KEY_PREFIX });

      // The turn may have finished the Battle, which the campaign map marks.
      queryClient.invalidateQueries({ queryKey: playerCampaignTilesKey(gameId, playerId) });
    }

    previousTurnKey.current = turnKey;
  }, [queryClient, gameId, playerId, turnKey]);

  return { turn, error: isOver ? null : query.error, refetch: query.refetch };
}

/** Ends the player's turn on a Battle. Pending until whose turn it is has been read again, whether or not it was refused. */
export function useEndBattleTurnMutation(
  gameId: number | undefined,
  playerId: number | undefined,
  battleId: number,
  { onSuccess, onError }: { onSuccess: (outcome: EndBattleTurnOutcome) => void; onError: (error: Error) => void },
) {
  const queryClient = useQueryClient();

  return useMutation<EndBattleTurnOutcome, Error, boolean>({
    mutationFn: (force) => postEndBattleTurn(battleId, force),
    onSuccess: (outcome) => {
      if (outcome.turnEnded) {
        // They include the Units that could still move in this Battle.
        queryClient.invalidateQueries({ queryKey: campaignPossibleActionsKey(gameId, playerId) });
      }

      onSuccess(outcome);
    },
    onError,
    onSettled: () => queryClient.invalidateQueries({ queryKey: CURRENT_BATTLE_TURN_KEY_PREFIX }),
  });
}
