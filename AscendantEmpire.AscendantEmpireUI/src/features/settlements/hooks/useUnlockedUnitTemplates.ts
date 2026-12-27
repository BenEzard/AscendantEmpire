import { useQuery } from "@tanstack/react-query";

import { toUnlockedUnitTemplates, type UnlockedUnitTemplate } from "@/features/settlements/components/forces/unitTemplates";
import { getPlayerTemplates } from "@/features/unitdesign/api/templatesApi";

/**
 * The unit templates the player may recruit from: the global ones they have unlocked, and their own designs.
 *
 * Never cached past its last reader: the Unit Designer saves designs without going through the query cache, so a kept copy could be out of date.
 */
export function useUnlockedUnitTemplatesQuery(gameId: number | undefined, playerId: number | undefined) {
  return useQuery<readonly UnlockedUnitTemplate[], Error>({
    queryKey: ["unlockedUnitTemplates", gameId, playerId],
    enabled: gameId != null && playerId != null,
    gcTime: 0,
    refetchOnWindowFocus: false,
    queryFn: async () => toUnlockedUnitTemplates(await getPlayerTemplates()),
  });
}
