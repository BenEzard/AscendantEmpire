import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import {
  getBattleMapPreview,
  getBattleMapPreviewVision,
  type BattleMapPreview,
  type BattleMapPreviewParams,
  type BattleMapPreviewVision,
  type BattleMapPreviewVisionParams,
} from "../api/battleMapPreviewApi";

export interface BattleMapPreviewResult {
  /** The last map that loaded. It stays set while the next one loads or fails. */
  map: BattleMapPreview | null;
  error: Error | null;
  isFetching: boolean;
  /** Asks again for the same map, which is how a failed request is retried. */
  refetch: () => void;
}

export function useBattleMapPreview(params: BattleMapPreviewParams): BattleMapPreviewResult {
  const { mapId, x, y, seed, size } = params;

  const query = useQuery<BattleMapPreview, Error>({
    queryKey: ["battleMapPreview", mapId, x, y, seed, size],
    refetchOnWindowFocus: false,
    retry: false,
    // The campaign tiles may have been painted since this map was last generated.
    staleTime: 0,
    queryFn: ({ signal }) => getBattleMapPreview(params, signal),
  });

  // Held here because keepPreviousData drops the old map when the next request fails.
  const [map, setMap] = useState<BattleMapPreview | null>(null);
  if (query.data && query.data !== map) {
    setMap(query.data);
  }

  return { map, error: query.error, isFetching: query.isFetching, refetch: () => void query.refetch() };
}

/** What can be seen from a tile of a previewed map. Null asks for nothing. */
export function useBattleMapPreviewVision(params: BattleMapPreviewVisionParams | null) {
  return useQuery<BattleMapPreviewVision, Error>({
    queryKey: ["battleMapPreviewVision", params],
    enabled: params != null,
    refetchOnWindowFocus: false,
    retry: false,
    // The campaign tiles may have been painted since the last check.
    staleTime: 0,
    queryFn: ({ signal }) => getBattleMapPreviewVision(params!, signal),
  });
}
