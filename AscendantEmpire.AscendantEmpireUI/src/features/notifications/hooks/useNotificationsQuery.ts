import { useQuery } from "@tanstack/react-query";

import { getPlayerNotifications, type PlayerNotification } from "../api/notificationsApi";

export const playerNotificationsKey = (gameId: number | undefined, playerId: number | undefined) => ["playerNotifications", gameId, playerId] as const;

/**
 * The player's digest of what changed in the round that just closed, and anybody who has introduced themselves since the player's last turn.
 *
 * Refetched on window focus, like the intelligence feed. The digest changes when other players end their turns, so in an asynchronous game it fills while this
 * tab sits in the background, and coming back to it is exactly when the player wants to read it. `gameId` and `playerId` only scope the cache — the request
 * takes both from the game token.
 */
export function usePlayerNotificationsQuery(gameId: number | undefined, playerId: number | undefined, enabled: boolean) {
  return useQuery<PlayerNotification[], Error>({
    queryKey: playerNotificationsKey(gameId, playerId),
    enabled: enabled && gameId != null && playerId != null,
    refetchOnWindowFocus: true,
    queryFn: () => getPlayerNotifications(),
  });
}
