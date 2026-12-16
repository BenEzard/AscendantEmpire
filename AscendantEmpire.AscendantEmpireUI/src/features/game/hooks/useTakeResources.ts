import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  getTakeResourcesOptions,
  takeResources,
  type TakeResourcesAssetLine,
  type TakeResourcesOptions,
  type TakeResourcesRequest,
  type TakeResourcesResult,
} from "@/features/game/api/takeResourcesApi";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { TILE_SUSTENANCE_KEY_PREFIX } from "@/features/map/hooks/useTileSustenance";
import { TILE_SUPPORT_KEY_PREFIX } from "@/features/map/hooks/useTileSupportLevels";
import { playerMapResourcesKey } from "@/features/map/hooks/usePlayerMapResources";

/** Cache key prefix for the take options, so they can be invalidated without knowing which selection asked. */
export const TAKE_RESOURCES_OPTIONS_KEY_PREFIX = ["takeResourcesOptions"] as const;

export function takeResourcesOptionsKey(forceIds: readonly number[] | null) {
  return [...TAKE_RESOURCES_OPTIONS_KEY_PREFIX, forceIds?.join(",") ?? null] as const;
}

/**
 * Fetches what the dialog opens with: what is on the tile, and what each selected force is carrying.
 *
 * Disabled until there is a selection, which is what lets the dialog mount closed without firing a request.
 *
 * **Never cached across openings.** Both times are overridden against the app-wide minute, because the key is the selection
 * alone: the same forces may be standing somewhere else by the next opening, with less of their turn left, and nothing but this
 * order's own mutation invalidates the key. A served cache entry would price a plan against the tile they were on before.
 */
export function useTakeResourcesOptionsQuery(forceIds: readonly number[] | null) {
  return useQuery<TakeResourcesOptions>({
    queryKey: takeResourcesOptionsKey(forceIds),
    queryFn: () => getTakeResourcesOptions(forceIds!),
    enabled: forceIds != null && forceIds.length > 0,
    retry: false,
    staleTime: 0,
    gcTime: 0,
  });
}

/**
 * Carries out a plan and refreshes everything it changed.
 *
 * **Refetches** the map rather than patching it, for the reason founding does: quantities moved off the tile and into banks,
 * and the observer patch has no way to express either half. The map resource estimates go with it, since the tilde figures the
 * player sees are derived from the quantities that just fell, and the tile's food with them where a resource was edible.
 */
export function useTakeResourcesMutation(
  gameId: number | undefined,
  playerId: number | undefined,
  opts?: {
    onSuccess?: (data: TakeResourcesResult) => void;
    onError?: (error: unknown) => void;
  },
) {
  const queryClient = useQueryClient();

  return useMutation<TakeResourcesResult, unknown, TakeResourcesRequest>({
    mutationFn: (request) => takeResources(request),
    onSuccess: (data) => {
      // The tile's resources have shrunk, and its forces are carrying something they were not.
      queryClient.invalidateQueries({ queryKey: playerCampaignTilesKey(gameId, playerId) });

      // Every force that picked up has spent its turn, so each cached verdict that judged it is wrong. The bare prefix rather
      // than a built key, because each selection is cached separately and these forces may sit in several.
      queryClient.invalidateQueries({ queryKey: ["forceContextActions"] });

      // A second order must be offered against what is left, which may now be nothing.
      queryClient.invalidateQueries({ queryKey: TAKE_RESOURCES_OPTIONS_KEY_PREFIX });

      // Where a resource was edible, the patches standing forces eat have just been carried off.
      queryClient.invalidateQueries({ queryKey: TILE_SUSTENANCE_KEY_PREFIX });
      queryClient.invalidateQueries({ queryKey: TILE_SUPPORT_KEY_PREFIX });

      // The player's estimates of the tile's resources are derived from the quantities this order reduced.
      queryClient.invalidateQueries({ queryKey: playerMapResourcesKey(gameId, playerId) });

      opts?.onSuccess?.(data);
    },
    onError: (error) => opts?.onError?.(error),
  });
}

/** Pools asset lines from several forces into one list per asset, so a haul reads as a haul rather than force by force. */
function pool(lines: readonly TakeResourcesAssetLine[][]): TakeResourcesAssetLine[] {
  const byAssetId = new Map<number, TakeResourcesAssetLine>();

  for (const line of lines.flat()) {
    const existing = byAssetId.get(line.assetId);

    byAssetId.set(line.assetId, existing == null ? { ...line } : { ...existing, amount: existing.amount + line.amount });
  }

  return [...byAssetId.values()].sort((first, second) => first.assetId - second.assetId);
}

function formatLines(lines: readonly TakeResourcesAssetLine[]): string {
  return lines.map((line) => `${line.amount.toLocaleString()} ${line.assetDisplayName}`).join(", ");
}

/**
 * How a completed order is announced.
 *
 * Reads out the assets rather than the raw units, because units are an internal measure — what the player cares about is what
 * is now in the holds. Says so when a resource ran out, since the button will be gone on the next look, and when the tile could
 * not meet the plan, since the player dragged against an estimate and deserves to know it was optimistic.
 */
export function describeTake(result: TakeResourcesResult): string {
  const gained = pool(result.forces.map((force) => force.gained));
  const shortfall = pool(result.forces.map((force) => force.shortfall));
  const exhausted = result.resources.filter((resource) => resource.isExhausted);

  const sentences = [gained.length > 0 ? `Loaded ${formatLines(gained)}.` : "Nothing was loaded."];

  if (shortfall.length > 0) {
    sentences.push(`There was not enough for ${formatLines(shortfall)}.`);
  }

  if (result.dropped.length > 0) {
    sentences.push(`Left ${formatLines(result.dropped)} on the tile.`);
  }

  if (result.banked.length > 0) {
    sentences.push(`Stored ${formatLines(result.banked)} in your settlement.`);
  }

  if (result.returned.length > 0) {
    sentences.push(`Returned ${formatLines(result.returned)} to the land.`);
  }

  if (exhausted.length > 0) {
    const names = exhausted.map((resource) => resource.displayName).join(" and ");

    sentences.push(exhausted.length === 1 ? `The ${names} is now exhausted.` : `The ${names} are now exhausted.`);
  }

  return sentences.join(" ");
}
