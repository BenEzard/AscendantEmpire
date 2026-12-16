import { useCallback, useEffect, useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { getMapExportDownload, postInitiateMapExport } from "../api/exportCampaignMapApi";
import { useProcessStatus } from "@/features/processing/hooks/useProcessStatus";

export type ExportPhase =
  | { phase: "idle" }
  | { phase: "starting" }
  | { phase: "polling"; processId: number }
  | { phase: "downloading"; processId: number }
  | { phase: "done" }
  | { phase: "error"; message: string };

export interface UseExportCampaignMapResult {
  exportPhase: ExportPhase;
  /** The latest progress value (0–100) from the polling response. */
  progressPercent: number;
  /** Initiate an export for the given map gallery entry. */
  startExport: (mapGalleryId: number) => void;
  /** Reset back to idle (e.g. when the user closes the dialog). */
  resetExport: () => void;
  /** True while any export phase other than idle is active. */
  isActive: boolean;
}

const IDLE: ExportPhase = { phase: "idle" };

/** Fetches the finished export and hands it to the browser as a download, resolving to the phase that leaves the export in. */
async function downloadExport(mapId: number, processId: number): Promise<ExportPhase> {
  try {
    const { blob, fileName } = await getMapExportDownload(mapId, processId);
    const url = URL.createObjectURL(blob);
    try {
      const anchor = document.createElement("a");
      anchor.href = url;
      anchor.download = fileName;
      document.body.appendChild(anchor);
      anchor.click();
      document.body.removeChild(anchor);
      return { phase: "done" };
    } finally {
      // Always release the object URL, even if appending/clicking the anchor throws,
      // so the blob isn't retained in memory.
      URL.revokeObjectURL(url);
    }
  } catch (err: unknown) {
    const message = err instanceof Error ? err.message : "Failed to download export.";
    return { phase: "error", message };
  }
}

export function useExportCampaignMap(): UseExportCampaignMapResult {
  const [exportPhase, setExportPhase] = useState<ExportPhase>(IDLE);
  // Held in local state so it persists through the download phase (when polling has stopped).
  const [progressPercent, setProgressPercent] = useState(0);

  // The map being exported, which the download needs once polling has finished.
  const [mapGalleryId, setMapGalleryId] = useState<number | null>(null);

  // --- POST /map-gallery/{id}/export ---
  const initiateMutation = useMutation({
    mutationFn: (id: number) => postInitiateMapExport(id),
    onSuccess: (processId: number) => {
      setExportPhase({ phase: "polling", processId });
    },
    onError: (err: unknown) => {
      const message = err instanceof Error ? err.message : "Failed to start export.";
      setExportPhase({ phase: "error", message });
    },
  });

  // --- Generic status polling (only while in the polling phase) ---
  const pollingProcessId = exportPhase.phase === "polling" ? exportPhase.processId : null;
  const poll = useProcessStatus(pollingProcessId);

  // --- Mirror polling progress so it survives the download phase, and react to the generic poll reaching a terminal state ---
  // Adjusted during render rather than in an effect, so the phase never lags the poll by a frame. The download itself is a side effect, so it
  // starts from the effect below once the phase says so.
  if (exportPhase.phase === "polling") {
    if (progressPercent !== poll.progressPercent) {
      setProgressPercent(poll.progressPercent);
    }

    if (poll.phase === "done" && mapGalleryId !== null) {
      setExportPhase({ phase: "downloading", processId: exportPhase.processId });
    } else if (poll.phase === "error") {
      setExportPhase({
        phase: "error",
        message: poll.errorMessage ?? "Export failed on the server.",
      });
    }
  }

  // --- Fetch the file once the export has finished ---
  const downloadingProcessId = exportPhase.phase === "downloading" ? exportPhase.processId : null;
  useEffect(() => {
    if (downloadingProcessId !== null && mapGalleryId !== null) {
      void downloadExport(mapGalleryId, downloadingProcessId).then(setExportPhase);
    }
  }, [downloadingProcessId, mapGalleryId]);

  const startExport = useCallback((id: number) => {
    setMapGalleryId(id);
    setProgressPercent(0);
    setExportPhase({ phase: "starting" });
    initiateMutation.mutate(id);
  }, [initiateMutation]);

  const resetExport = useCallback(() => {
    setExportPhase(IDLE);
    setProgressPercent(0);
    setMapGalleryId(null);
  }, []);

  const isActive = exportPhase.phase !== "idle";

  return { exportPhase, progressPercent, startExport, resetExport, isActive };
}
