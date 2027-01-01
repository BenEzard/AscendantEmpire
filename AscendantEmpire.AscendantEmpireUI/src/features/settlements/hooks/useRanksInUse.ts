import { useQuery } from "@tanstack/react-query";

import { getOfficerRanks } from "@/features/game/advisors/military/militaryApi";
import { toRanksInUse, type RanksInUse } from "@/features/settlements/components/forces/commandTroopLimit";

/**
 * The officer ranks the player has unlocked and in use.
 *
 * Never cached past its last reader: the Military Advisor saves ranks without going through the query cache, so a kept copy could be out of date.
 */
export function useRanksInUseQuery(gameId: number | undefined, playerId: number | undefined) {
  return useQuery<RanksInUse, Error>({
    queryKey: ["ranksInUse", gameId, playerId],
    enabled: gameId != null && playerId != null,
    gcTime: 0,
    refetchOnWindowFocus: false,
    queryFn: async () => toRanksInUse(await getOfficerRanks()),
  });
}
