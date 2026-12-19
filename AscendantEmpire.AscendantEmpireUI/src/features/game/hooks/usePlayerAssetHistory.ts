import { useQuery } from "@tanstack/react-query";
import { getPlayerAssetHistory, type PlayerAssetHistory } from "@/features/game/api/playerAssetHistoryApi";

/** Cache key prefix covering every asset's history, so they can be invalidated without knowing which the player has looked at. */
export const PLAYER_ASSET_HISTORY_KEY_PREFIX = ["playerAssetHistory"] as const;

export const playerAssetHistoryKey = (gameId: number | undefined, playerId: number | undefined, assetId: number | undefined) =>
  [...PLAYER_ASSET_HISTORY_KEY_PREFIX, gameId, playerId, assetId] as const;

/**
 * How the player's stock of one asset has moved, round by round.
 *
 * Always stale, so it is read again each time the Resource Manager opens: the current round's figures are live and move with anything that spends.
 */
export function usePlayerAssetHistoryQuery(gameId: number | undefined, playerId: number | undefined, assetId: number | undefined, enabled: boolean) {
  return useQuery<PlayerAssetHistory, Error>({
    queryKey: playerAssetHistoryKey(gameId, playerId, assetId),
    enabled: enabled && gameId != null && playerId != null && assetId != null,
    retry: false,
    staleTime: 0,
    refetchOnWindowFocus: true,
    queryFn: () => getPlayerAssetHistory(assetId!),
  });
}
