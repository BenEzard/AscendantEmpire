import { useQuery } from "@tanstack/react-query";
import { getOpenEncounters, type Encounter } from "../api/encountersApi";

export const openEncountersKey = (gameId: number | undefined, playerId: number | undefined) => ["openEncounters", gameId, playerId] as const;

/**
 * The encounters waiting on the player, for their own turn only.
 *
 * Never treated as fresh, because other players move between one of this player's turns and the next. The ids only scope the cache: the request takes both from the game token.
 */
export function useOpenEncountersQuery(gameId: number | undefined, playerId: number | undefined, enabled: boolean) {
  return useQuery<Encounter[], Error>({
    queryKey: openEncountersKey(gameId, playerId),
    enabled: enabled && gameId != null && playerId != null,
    staleTime: 0,
    queryFn: () => getOpenEncounters(),
  });
}
