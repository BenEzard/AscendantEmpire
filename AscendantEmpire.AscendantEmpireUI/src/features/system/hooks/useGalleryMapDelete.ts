import { useCallback, useState } from "react";
import { useMutation } from "@tanstack/react-query";

import { useProcessStatus } from "@/features/processing/hooks/useProcessStatus";

import { deleteGalleryMap } from "../api/galleryMapsApi";

/**
 * Where a gallery map delete has got to.
 *
 * `starting` covers the DELETE call itself, `polling` the background purge it queued: the map is still there when the
 * endpoint returns.
 */
export type GalleryMapDeletePhase =
  | { phase: "idle" }
  | { phase: "starting"; mapId: number }
  | { phase: "polling"; mapId: number; processId: number }
  | { phase: "done"; mapId: number }
  | { phase: "error"; mapId: number; message: string };

export interface UseGalleryMapDeleteResult {
  deletePhase: GalleryMapDeletePhase;
  /** The latest progress value (0–100) from the polling response. */
  progressPercent: number;
  /** The map currently being deleted, or null when idle or finished. */
  deletingMapId: number | null;
  /** Start deleting a map. Confirmation is the caller's job — this asks nothing. */
  startDelete: (mapId: number) => void;
  /** Reset back to idle (e.g. when the user closes the progress dialog). */
  resetDelete: () => void;
  /** True while any phase other than idle is active. */
  isActive: boolean;
}

const IDLE: GalleryMapDeletePhase = { phase: "idle" };

/** Drives a gallery map deletion: initiate → poll → done. The same shape as {@link useGameDelete}. */
export function useGalleryMapDelete(): UseGalleryMapDeleteResult {
  const [deletePhase, setDeletePhase] = useState<GalleryMapDeletePhase>(IDLE);
  // Held in local state so the last value survives the phase change to done, rather than snapping back to 0.
  const [progressPercent, setProgressPercent] = useState(0);

  const initiateMutation = useMutation({
    mutationFn: (mapId: number) => deleteGalleryMap(mapId),
    onSuccess: (processId: number, mapId: number) => {
      setDeletePhase({ phase: "polling", mapId, processId });
    },
    onError: (err: unknown, mapId: number) => {
      const message = err instanceof Error ? err.message : "Failed to start the deletion.";
      setDeletePhase({ phase: "error", mapId, message });
    },
  });

  const pollingProcessId = deletePhase.phase === "polling" ? deletePhase.processId : null;
  const poll = useProcessStatus(pollingProcessId);

  // Adjusted during render rather than in an effect, so the phase never lags the poll by a frame.
  if (deletePhase.phase === "polling") {
    if (poll.phase === "done") {
      setProgressPercent(100);
      setDeletePhase({ phase: "done", mapId: deletePhase.mapId });
    } else {
      if (progressPercent !== poll.progressPercent) {
        setProgressPercent(poll.progressPercent);
      }

      if (poll.phase === "error") {
        setDeletePhase({
          phase: "error",
          mapId: deletePhase.mapId,
          message: poll.errorMessage ?? "The deletion failed on the server.",
        });
      }
    }
  }

  const startDelete = useCallback((mapId: number) => {
    setProgressPercent(0);
    setDeletePhase({ phase: "starting", mapId });
    initiateMutation.mutate(mapId);
  }, [initiateMutation]);

  const resetDelete = useCallback(() => {
    setDeletePhase(IDLE);
    setProgressPercent(0);
  }, []);

  const deletingMapId = deletePhase.phase === "starting" || deletePhase.phase === "polling" ? deletePhase.mapId : null;

  return {
    deletePhase,
    progressPercent,
    deletingMapId,
    startDelete,
    resetDelete,
    isActive: deletePhase.phase !== "idle",
  };
}
