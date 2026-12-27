import { useQuery } from "@tanstack/react-query";

import { getOrganisationStructure, getOrganisationTags } from "@/features/game/advisors/military/militaryApi";
import { toCommissionedOrganisation, toUnledOrganisation, type ForceOrganisation } from "@/features/settlements/components/forces/forceOrganisation";

/**
 * How the player has organised each of the given organisation tags, keyed by tag code. A code with no tag is left out, and no codes loads nothing.
 *
 * Never cached past its last reader: the Military Advisor saves structures without going through the query cache, so a kept copy could be out of date.
 */
export function useForceOrganisationsQuery(gameId: number | undefined, playerId: number | undefined, organisationCodes: readonly string[]) {
  return useQuery<ReadonlyMap<string, ForceOrganisation>, Error>({
    queryKey: ["forceOrganisations", gameId, playerId, organisationCodes],
    enabled: gameId != null && playerId != null && organisationCodes.length > 0,
    gcTime: 0,
    refetchOnWindowFocus: false,
    queryFn: async () => {
      const tags = (await getOrganisationTags()).filter((tag) => organisationCodes.includes(tag.code));
      const entries = await Promise.all(
        tags.map(async (tag): Promise<[string, ForceOrganisation]> => [
          tag.code,
          tag.leadershipModel === "Unled" ? toUnledOrganisation(tag) : toCommissionedOrganisation(await getOrganisationStructure(tag.id)),
        ]),
      );

      return new Map(entries);
    },
  });
}
