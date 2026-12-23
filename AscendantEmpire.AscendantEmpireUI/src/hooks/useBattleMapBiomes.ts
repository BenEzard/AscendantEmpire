import { useQuery } from "@tanstack/react-query";
import { getBattleMapBiomes } from "@/api/biomesApi";

export const battleMapBiomesKey = ["biomes", "battle-map"] as const;

/** The Battle Map Biome catalogue. It changes only when the database is seeded, so it is fetched once and kept. */
export function useBattleMapBiomesQuery() {
  return useQuery({
    queryKey: battleMapBiomesKey,
    queryFn: getBattleMapBiomes,
    staleTime: Infinity,
  });
}
