import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  deployForce,
  getBattleMapVision,
  getPlayerBattleMap,
  getPlayerBattleMapTiles,
  setBattleGroups,
  splitBattleForce,
  stepBattleForce,
  type BattleGroup,
  type BattleMapPosition,
  type BattleMapVision,
  type BattleMapVisionParams,
  type BattleSplitPart,
  type BattleStep,
  type Deployment,
  type PlayerBattleMap,
} from "@/features/game/api/playerBattleMapApi";

/** Covers every battle map the player has open or cached. */
export const PLAYER_BATTLE_MAP_KEY_PREFIX = ["playerBattleMap"] as const;

export const playerBattleMapTilesKey = (gameId: number | undefined, playerId: number | undefined) => ["playerBattleMapTiles", gameId, playerId] as const;

/** Never cached after it closes, so reopening a map cannot show the enemies of the last visit first. */
export function usePlayerBattleMapQuery(gameId: number | undefined, playerId: number | undefined, x: number, y: number) {
  return useQuery<PlayerBattleMap, Error>({
    queryKey: [...PLAYER_BATTLE_MAP_KEY_PREFIX, gameId, playerId, x, y],
    enabled: gameId != null && playerId != null,
    staleTime: 0,
    gcTime: 0,
    retry: false,
    queryFn: ({ signal }) => getPlayerBattleMap(x, y, signal),
  });
}

/** Divides a Force into groups for its battle, and refreshes the battle map. */
export function useSetBattleGroupsMutation(onSuccess: () => void) {
  const queryClient = useQueryClient();

  return useMutation<void, Error, BattleGroup[]>({
    mutationFn: (groups) => setBattleGroups(groups),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: PLAYER_BATTLE_MAP_KEY_PREFIX });
      onSuccess();
    },
  });
}

/** Puts a Force onto the battle map. Pending until the map has been fetched again, whether or not it was refused. */
export function useDeployForceMutation() {
  const queryClient = useQueryClient();

  return useMutation<void, Error, Deployment>({
    mutationFn: (deployment) => deployForce(deployment),
    onSettled: () => queryClient.invalidateQueries({ queryKey: PLAYER_BATTLE_MAP_KEY_PREFIX }),
  });
}

/** Steps a Force across the battle map. Pending until the map has been fetched again, whether or not it was refused. */
export function useStepBattleForceMutation(onError: (error: Error) => void) {
  const queryClient = useQueryClient();

  return useMutation<void, Error, BattleStep>({
    mutationFn: (step) => stepBattleForce(step),
    onError,
    onSettled: () => queryClient.invalidateQueries({ queryKey: PLAYER_BATTLE_MAP_KEY_PREFIX }),
  });
}

/** Splits a Force on the battle map. Pending until the map has been fetched again, whether or not it was refused. */
export function useSplitBattleForceMutation() {
  const queryClient = useQueryClient();

  return useMutation<void, Error, BattleSplitPart[]>({
    mutationFn: (parts) => splitBattleForce(parts),
    onSettled: () => queryClient.invalidateQueries({ queryKey: PLAYER_BATTLE_MAP_KEY_PREFIX }),
  });
}

/** Refetched on every focus,however fresh, because another player can start a battle while this tab sits in the background. */
export function usePlayerBattleMapTilesQuery(gameId: number | undefined, playerId: number | undefined, enabled: boolean) {
  return useQuery<BattleMapPosition[], Error>({
    queryKey: playerBattleMapTilesKey(gameId, playerId),
    enabled: enabled && gameId != null && playerId != null,
    refetchOnWindowFocus: "always",
    queryFn: () => getPlayerBattleMapTiles(),
  });
}

/** Keeps the last answer on screen while the next one loads. Null asks for nothing. */
export function useBattleMapVisionQuery(params: BattleMapVisionParams | null) {
  return useQuery<BattleMapVision, Error>({
    queryKey: ["battleMapVision", params],
    enabled: params != null,
    retry: false,
    placeholderData: keepPreviousData,
    queryFn: ({ signal }) => getBattleMapVision(params!, signal),
  });
}
