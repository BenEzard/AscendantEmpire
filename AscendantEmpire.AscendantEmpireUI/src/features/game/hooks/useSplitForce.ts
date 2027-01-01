import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { getSplitOfficers, splitFormations, type SplitFormationsRequest, type SplitOfficer } from "@/features/game/api/splitForceApi";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { TILE_SUSTENANCE_KEY_PREFIX } from "@/features/map/hooks/useTileSustenance";
import { TILE_SUPPORT_KEY_PREFIX } from "@/features/map/hooks/useTileSupportLevels";

/** The officers a Command has to share out when it is split. Never cached past the dialog, because splits and losses both change them. Asks nothing without a Command. */
export function useSplitOfficersQuery(commandId: number | undefined) {
  return useQuery<SplitOfficer[], Error>({
    queryKey: ["splitOfficers", commandId],
    enabled: commandId != null,
    gcTime: 0,
    refetchOnWindowFocus: false,
    queryFn: () => getSplitOfficers(commandId!),
  });
}

/**
 * Splits a force, and refreshes everything that changed.
 *
 * **Refetches** the map rather than patching it, for the same reason founding does: a split adds forces to a tile and reduces
 * the one already there, and the observer patch has no way to express the arrival of several forces at once. The refetch is
 * also what picks up each new force's own sight.
 */
export function useSplitFormationsMutation(gameId: number | undefined, playerId: number | undefined, onSuccess: (request: SplitFormationsRequest) => void) {
  const queryClient = useQueryClient();

  return useMutation<void, Error, SplitFormationsRequest>({
    mutationFn: (request) => splitFormations(request),
    onSuccess: (_nothing, request) => {
      // Several forces now stand where one did, and what the player can see may have changed with them.
      queryClient.invalidateQueries({ queryKey: playerCampaignTilesKey(gameId, playerId) });

      // Every cached verdict that judged the original force is wrong: it is smaller, and it has spent its turn. The bare
      // prefix rather than a built key, because each selection is cached separately and this force may sit in several.
      queryClient.invalidateQueries({ queryKey: ["forceContextActions"] });

      // The tile now carries more forces drawing on it, though the headcount standing there is unchanged.
      queryClient.invalidateQueries({ queryKey: TILE_SUSTENANCE_KEY_PREFIX });
      queryClient.invalidateQueries({ queryKey: TILE_SUPPORT_KEY_PREFIX });

      onSuccess(request);
    },
  });
}
