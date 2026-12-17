import { useCallback, useState } from "react";
import { useMutation } from "@tanstack/react-query";

import { useProcessStatus } from "@/features/processing/hooks/useProcessStatus";

import { deleteAllGames, deleteGame } from "../api/gamesApi";

/** What a delete is aimed at: one game by id, or every game at once. */
export type GameDeleteTarget = number | "all";

/**
 * Where a delete has got to.
 *
 * `starting` covers the DELETE call itself, `polling` the background purge it queued. The two are separate because
 * the endpoint returns as soon as the job is accepted — the games are still there at that point.
 */
export type GameDeletePhase =
  | { phase: "idle" }
  | { phase: "starting"; target: GameDeleteTarget }
  | { phase: "polling"; target: GameDeleteTarget; processId: number }
  | { phase: "done"; target: GameDeleteTarget }
  | { phase: "error"; target: GameDeleteTarget; message: string };

export interface UseGameDeleteResult {
  deletePhase: GameDeletePhase;
  /** The latest progress value (0–100) from the polling response. */
  progressPercent: number;
  /** What is currently being deleted, or null when idle or finished. */
  deletingTarget: GameDeleteTarget | null;
  /** Start deleting one game, or every game. Confirmation is the caller's job — this asks nothing. */
  startDelete: (target: GameDeleteTarget) => void;
  /** Reset back to idle (e.g. when the user closes the progress dialog). */
  resetDelete: () => void;
  /** True while any phase other than idle is active. */
  isActive: boolean;
}

const IDLE: GameDeletePhase = { phase: "idle" };

/**
 * Drives a game deletion: initiate → poll → done. Modelled on {@link useCatalogueExport}, minus the download step,
 * since a purge produces no file.
 */
export function useGameDelete(): UseGameDeleteResult {
  const [deletePhase, setDeletePhase] = useState<GameDeletePhase>(IDLE);
  // Held in local state so the last value survives the phase change to done, rather than snapping back to 0.
  const [progressPercent, setProgressPercent] = useState(0);

  // --- DELETE /games/{gameId} or DELETE /games ---
  const initiateMutation = useMutation({
    mutationFn: (target: GameDeleteTarget) => (target === "all" ? deleteAllGames() : deleteGame(target)),
    onSuccess: (processId: number, target: GameDeleteTarget) => {
      setDeletePhase({ phase: "polling", target, processId });
    },
    onError: (err: unknown, target: GameDeleteTarget) => {
      const message = err instanceof Error ? err.message : "Failed to start the deletion.";
      setDeletePhase({ phase: "error", target, message });
    },
  });

  // --- Generic status polling (only while in the polling phase) ---
  const pollingProcessId = deletePhase.phase === "polling" ? deletePhase.processId : null;
  const poll = useProcessStatus(pollingProcessId);

  // --- Mirror polling progress so it survives the terminal phases, and react to the generic poll reaching one ---
  // Adjusted during render rather than in an effect, so the phase never lags the poll by a frame.
  if (deletePhase.phase === "polling") {
    if (poll.phase === "done") {
      setProgressPercent(100);
      setDeletePhase({ phase: "done", target: deletePhase.target });
    } else {
      if (progressPercent !== poll.progressPercent) {
        setProgressPercent(poll.progressPercent);
      }

      if (poll.phase === "error") {
        setDeletePhase({
          phase: "error",
          target: deletePhase.target,
          message: poll.errorMessage ?? "The deletion failed on the server.",
        });
      }
    }
  }

  const startDelete = useCallback((target: GameDeleteTarget) => {
    setProgressPercent(0);
    setDeletePhase({ phase: "starting", target });
    initiateMutation.mutate(target);
  }, [initiateMutation]);

  const resetDelete = useCallback(() => {
    setDeletePhase(IDLE);
    setProgressPercent(0);
  }, []);

  // Only report a delete as underway while the work is still going; once it is done or has failed the rows should
  // go back to being ordinary rows (or disappear on the next reload).
  const deletingTarget = deletePhase.phase === "starting" || deletePhase.phase === "polling" ? deletePhase.target : null;

  return {
    deletePhase,
    progressPercent,
    deletingTarget,
    startDelete,
    resetDelete,
    isActive: deletePhase.phase !== "idle",
  };
}
