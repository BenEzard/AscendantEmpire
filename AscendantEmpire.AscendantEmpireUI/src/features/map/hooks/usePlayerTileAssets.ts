import { useQuery } from "@tanstack/react-query";
import { getPlayerTileAssets, type PlayerTileAsset } from "../api/playerTileAssetApi";
import { playerMapResourcesKey } from "./usePlayerMapResources";

/** Under the map-resources key so every invalidation of that read, which already covers every order that can move a pile, refetches this too. */
export const playerTileAssetsKey = (gameId: number | undefined, playerId: number | undefined) =>
  [...playerMapResourcesKey(gameId, playerId), "tileAssets"] as const;

/**
 * Every pile of dropped assets the player knows of, for drawing on the map tiles.
 *
 * `gameId` and `playerId` only scope the cache — the request takes both from the game token.
 */
export function usePlayerTileAssetsQuery(gameId: number | undefined, playerId: number | undefined, enabled: boolean) {
  return useQuery<PlayerTileAsset[], Error>({
    queryKey: playerTileAssetsKey(gameId, playerId),
    enabled: enabled && gameId != null && playerId != null,
    refetchOnWindowFocus: true,
    queryFn: () => getPlayerTileAssets(),
  });
}
