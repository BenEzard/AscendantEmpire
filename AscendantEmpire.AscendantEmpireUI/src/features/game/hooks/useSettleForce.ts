import { useMutation, useQueryClient } from "@tanstack/react-query";
import { settleForce, type SettleForceRequest, type SettleForceResult } from "@/features/game/api/settleForceApi";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { TILE_SUSTENANCE_KEY_PREFIX } from "@/features/map/hooks/useTileSustenance";
import { TILE_SUPPORT_KEY_PREFIX } from "@/features/map/hooks/useTileSupportLevels";
import { playerMapResourcesKey } from "@/features/map/hooks/usePlayerMapResources";
import { campaignPossibleActionsKey } from "./useCampaignPossibleActions";

/**
 * Founds a settlement, leaving the settlers on the tile to build it, and refreshes everything the founding changed.
 *
 * Unlike `useForceStepMutation` this **refetches** the map rather than patching it. Founding adds a structure and may split a
 * new builder force off the founder, which the step merge cannot express. The refetch is also the only way to pick up the
 * structure's own sight, which may reach further than the force's did.
 */
/**
 * How a founding is announced, wherever it was started from.
 *
 * Shared because a village is founded through the naming dialog and a camp straight off the toolbar button, and the two
 * should not drift into reporting the same event differently. A camp has no name, so it is described by its tier.
 */
export function describeFounding(result: SettleForceResult): string {
  const what = result.name ?? `Your ${result.tier.toLowerCase()}`;
  const turns = `${result.turnsToComplete} turn${result.turnsToComplete === 1 ? "" : "s"}`;

  return `${what} founded with ${result.settlerCount} people. Ready in ${turns}.`;
}

export function useSettleForceMutation(
  gameId: number | undefined,
  playerId: number | undefined,
  opts?: {
    onSuccess?: (data: SettleForceResult) => void;
    onError?: (error: unknown) => void;
  },
) {
  const queryClient = useQueryClient();

  return useMutation<SettleForceResult, unknown, SettleForceRequest>({
    mutationFn: (request) => settleForce(request),
    onSuccess: (data) => {
      // The whole view: a force has gone, a structure has appeared, and what the player can see may have changed with it.
      queryClient.invalidateQueries({ queryKey: playerCampaignTilesKey(gameId, playerId) });

      // The settler is now a builder with no actions, so every cached verdict that judged it is wrong. The bare prefix rather than
      // a built key: each selection is cached separately, and the founder may sit in several of those entries.
      queryClient.invalidateQueries({ queryKey: ["forceContextActions"] });

      // The builder moves from the Forces needing orders to those that have them.
      queryClient.invalidateQueries({ queryKey: campaignPossibleActionsKey(gameId, playerId) });

      // A structure now stands on the tile and a builder may have split off, so what the tile supports and what draws on it have changed.
      queryClient.invalidateQueries({ queryKey: TILE_SUSTENANCE_KEY_PREFIX });
      queryClient.invalidateQueries({ queryKey: TILE_SUPPORT_KEY_PREFIX });

      // A settlement watches further than the force that founded it, and a MapResource estimate is only reported for a tile in sight.
      queryClient.invalidateQueries({ queryKey: playerMapResourcesKey(gameId, playerId) });

      opts?.onSuccess?.(data);
    },
    onError: (error) => opts?.onError?.(error),
  });
}
