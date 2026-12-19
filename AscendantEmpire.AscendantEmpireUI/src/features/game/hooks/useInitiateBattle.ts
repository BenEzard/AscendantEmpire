import { useMutation, useQueryClient } from "@tanstack/react-query";
import { initiateBattle, type InitiateBattleResult } from "@/features/game/api/initiateBattleApi";
import { knownForcesKey, sightingReportsKey } from "@/features/intelligence/hooks/useIntelligenceQueries";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { playerMapResourcesKey } from "@/features/map/hooks/usePlayerMapResources";
import { TILE_SUPPORT_KEY_PREFIX } from "@/features/map/hooks/useTileSupportLevels";
import { TILE_SUSTENANCE_KEY_PREFIX } from "@/features/map/hooks/useTileSustenance";
import { campaignPossibleActionsKey } from "./useCampaignPossibleActions";

/** Attacks the enemies sharing the forces' tile, and refreshes everything a battle starting may have changed. */
export function useInitiateBattleMutation(
  gameId: number | undefined,
  playerId: number | undefined,
  opts?: { onSuccess?: () => void; onError?: (error: unknown) => void },
) {
  const queryClient = useQueryClient();

  return useMutation<InitiateBattleResult, unknown, readonly number[]>({
    mutationFn: (unitInstanceIds) => initiateBattle(unitInstanceIds),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: playerCampaignTilesKey(gameId, playerId) });
      queryClient.invalidateQueries({ queryKey: playerMapResourcesKey(gameId, playerId) });
      queryClient.invalidateQueries({ queryKey: TILE_SUSTENANCE_KEY_PREFIX });
      queryClient.invalidateQueries({ queryKey: TILE_SUPPORT_KEY_PREFIX });
      queryClient.invalidateQueries({ queryKey: knownForcesKey(gameId, playerId) });
      queryClient.invalidateQueries({ queryKey: sightingReportsKey(gameId, playerId) });

      // The forces are in battle now, so their actions and the needs-orders list are both out of date.
      queryClient.invalidateQueries({ queryKey: ["forceContextActions"] });
      queryClient.invalidateQueries({ queryKey: campaignPossibleActionsKey(gameId, playerId) });

      opts?.onSuccess?.();
    },
    onError: (error) => {
      // A refusal usually means the enemy has gone, so the button that offered the attack is stale.
      queryClient.invalidateQueries({ queryKey: ["forceContextActions"] });

      opts?.onError?.(error);
    },
  });
}
