import { useQuery } from "@tanstack/react-query";
import { getGamePlayers, type GamePlayer } from "@/features/game/api/gamePlayersApi";

/** Keyed on the player as well as the game, because two players of one game have met different peoples. */
export const gamePlayersKey = (gameId: number | undefined, playerId: number | undefined) => ["gamePlayers", gameId, playerId] as const;

/**
 * The player and everybody they have met in the entered game.
 *
 * Refetched on every focus, however fresh, because another player can make the introduction while this tab sits in the background. The ids are only the cache key: the request takes the game and player from the token.
 */
export function useGamePlayersQuery(gameId: number | undefined, playerId: number | undefined, enabled: boolean) {
  return useQuery<GamePlayer[], Error>({
    queryKey: gamePlayersKey(gameId, playerId),
    enabled: enabled && gameId != null && playerId != null,
    refetchOnWindowFocus: "always",
    queryFn: () => getGamePlayers(),
  });
}
