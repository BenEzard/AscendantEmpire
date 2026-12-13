import { useMutation, useQueryClient } from "@tanstack/react-query";
import { cancelForceActivity, type CancelForceActivityResult } from "@/features/game/api/cancelForceActivityApi";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { TILE_SUSTENANCE_KEY_PREFIX } from "@/features/map/hooks/useTileSustenance";
import { TILE_SUPPORT_KEY_PREFIX } from "@/features/map/hooks/useTileSupportLevels";
import { playerMapResourcesKey } from "@/features/map/hooks/usePlayerMapResources";
import { campaignPossibleActionsKey } from "./useCampaignPossibleActions";

/** Cancels what a force is engaged in, and refreshes everything that may have changed with it. */
export function useCancelForceActivityMutation(
  gameId: number | undefined,
  playerId: number | undefined,
  opts?: { onSuccess?: (data: CancelForceActivityResult) => void },
) {
  const queryClient = useQueryClient();

  return useMutation<CancelForceActivityResult, unknown, number>({
    mutationFn: (unitInstanceId) => cancelForceActivity(unitInstanceId),
    onSuccess: (data) => {
      // A structure, and its sight, may have left the map.
      queryClient.invalidateQueries({ queryKey: playerCampaignTilesKey(gameId, playerId) });
      queryClient.invalidateQueries({ queryKey: playerMapResourcesKey(gameId, playerId) });
      queryClient.invalidateQueries({ queryKey: TILE_SUSTENANCE_KEY_PREFIX });
      queryClient.invalidateQueries({ queryKey: TILE_SUPPORT_KEY_PREFIX });

      // The force can take orders again, so its actions and the needs-orders list are both out of date.
      queryClient.invalidateQueries({ queryKey: ["forceContextActions"] });
      queryClient.invalidateQueries({ queryKey: campaignPossibleActionsKey(gameId, playerId) });

      opts?.onSuccess?.(data);
    },
  });
}
