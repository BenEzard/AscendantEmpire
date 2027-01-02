import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { CampaignMapTileDto, CampaignMapTilesResponse } from "@/features/map/api/playerCampaignMapApi";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import type { MovementMode } from "@/types/map/MovementMode";
import { getMovementModeOptions, setMovementMode, type MovementModeOptions, type SetMovementModeRequest } from "../api/movementModeApi";

/** Under the forceContextActions prefix, so whatever spends a force's movement refreshes this too. */
const movementModeOptionsKey = (forceIds: readonly number[]) => ["forceContextActions", "movementMode", forceIds.join(",")] as const;

export function useMovementModeOptionsQuery(forceIds: readonly number[]) {
  return useQuery<MovementModeOptions, Error>({
    queryKey: movementModeOptionsKey(forceIds),
    enabled: forceIds.length > 0,
    queryFn: () => getMovementModeOptions(forceIds),
  });
}

/** The mode of each of the player's own units on the map. An enemy's is never sent. */
export function readMovementModes(tiles: readonly CampaignMapTileDto[] | undefined): ReadonlyMap<number, MovementMode> {
  const modes = new Map<number, MovementMode>();

  for (const force of (tiles ?? []).flatMap((tile) => tile.forces ?? [])) {
    if (force.movementMode != null) {
      modes.set(force.id, force.movementMode);
    }
  }

  return modes;
}

/** Changes the forces' mode, and writes it into the cached map rather than reading the whole map again. */
export function useSetMovementModeMutation(gameId: number | undefined, playerId: number | undefined, opts?: { onSuccess?: () => void }) {
  const queryClient = useQueryClient();

  return useMutation<void, Error, SetMovementModeRequest>({
    mutationFn: setMovementMode,
    onSuccess: (_data, { unitInstanceIds, movementMode }) => {
      queryClient.setQueryData(playerCampaignTilesKey(gameId, playerId), (map: CampaignMapTilesResponse | undefined) =>
        map == null ? map : { ...map, tiles: map.tiles.map((tile) => withMode(tile, unitInstanceIds, movementMode)) },
      );

      opts?.onSuccess?.();
    },
    // A refusal means what the toolbar knew about the forces is out of date.
    onError: () => queryClient.invalidateQueries({ queryKey: ["forceContextActions"] }),
  });
}

/** Leaves a tile without any of the forces as the same object, so the memoised grid does not redraw it. */
function withMode(tile: CampaignMapTileDto, unitInstanceIds: readonly number[], movementMode: MovementMode): CampaignMapTileDto {
  return tile.forces?.some((force) => unitInstanceIds.includes(force.id))
    ? { ...tile, forces: tile.forces.map((force) => (unitInstanceIds.includes(force.id) ? { ...force, movementMode } : force)) }
    : tile;
}
