import { useCallback, useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useCurrentCampaignTurnQuery } from "@/features/game/hooks/useCurrentCampaignTurn";
import { useInitiateBattleMutation } from "@/features/game/hooks/useInitiateBattle";
import type { ToastVariant } from "@/hooks/useToast";
import type { Encounter, EncounterOption } from "../api/encountersApi";
import { useAnswerEncounterMutation } from "./useAnswerEncounter";
import { useMakeContactMutation } from "./useMakeContact";
import { openEncountersKey, useOpenEncountersQuery } from "./useOpenEncounters";

interface UseEncounterDialogOptions {
  gameId: number | undefined;
  playerId: number | undefined;
  enabled: boolean;
  openToast: (message: string, variant?: ToastVariant) => void;
  onIntroduced: (playerIds: readonly number[]) => void;
}

const NONE_DISMISSED: ReadonlySet<number> = new Set();

/** Decides which encounter the player is being asked about, and carries out what they choose. */
export function useEncounterDialog({ gameId, playerId, enabled, openToast, onIntroduced }: UseEncounterDialogOptions) {
  const queryClient = useQueryClient();

  const { data: currentTurn } = useCurrentCampaignTurnQuery(gameId, enabled);
  const isPlayersTurn = enabled && currentTurn != null && currentTurn.playerId === playerId;

  const { data: encounters } = useOpenEncountersQuery(gameId, playerId, isPlayersTurn);

  // Tiles whose dialog was closed without choosing. Nothing is sent, so the server still has them open.
  const [dismissedTileIds, setDismissedTileIds] = useState(NONE_DISMISSED);
  const [refusal, setRefusal] = useState<{ tileId: number; message: string } | null>(null);

  // A new turn asks again. Adjusted during render, so the dialog is there as the turn opens.
  const turn = isPlayersTurn ? currentTurn.currentRoundNumber : null;
  const [seenTurn, setSeenTurn] = useState(turn);
  if (turn !== seenTurn) {
    setSeenTurn(turn);
    setDismissedTileIds(NONE_DISMISSED);
    setRefusal(null);
  }

  const encounter = isPlayersTurn ? (encounters?.find(({ campaignMapTileId }) => !dismissedTileIds.has(campaignMapTileId)) ?? null) : null;

  const makeContact = useMakeContactMutation(gameId, playerId, { onSuccess: (result) => onIntroduced(result.introducedPlayerIds) });
  const answer = useAnswerEncounterMutation(gameId, playerId);
  const attack = useInitiateBattleMutation(gameId, playerId, { onSuccess: () => openToast("Battle has begun!", "warning") });

  /** Says why in the dialog, or in a toast when the encounter has gone and taken its dialog with it. */
  const showRefusal = (tileId: number, error: unknown) => {
    const message = error instanceof Error ? error.message : "That could not be done.";
    const stillOpen = queryClient.getQueryData<Encounter[]>(openEncountersKey(gameId, playerId))?.some(({ campaignMapTileId }) => campaignMapTileId === tileId);

    if (stillOpen) {
      setRefusal({ tileId, message });
    } else {
      openToast(message, "danger");
    }
  };

  const choose = (option: EncounterOption) => {
    if (encounter == null) {
      return;
    }

    const tileId = encounter.campaignMapTileId;
    // Called once the mutation has read the encounters again.
    const onError = (error: unknown) => showRefusal(tileId, error);

    setRefusal(null);

    switch (option) {
      case "MakeContact":
        makeContact.mutate({ unitInstanceIds: encounter.ownUnitInstanceIds, onlyOnSharedTile: true }, { onError });
        break;
      case "Attack":
        attack.mutate(encounter.attackingUnitInstanceIds, { onError });
        break;
      case "RemainHidden":
      case "LeaveBe":
        answer.mutate(tileId, { onError });
        break;
    }
  };

  /** Closes the dialog without answering, until the next step or turn. */
  const dismiss = () => {
    if (encounter != null) {
      setDismissedTileIds((current) => new Set([...current, encounter.campaignMapTileId]));
    }
  };

  /** Asks again about everything still open, once the list has caught up with the step. */
  const onForceStepped = useCallback(async () => {
    // Joins the refetch the step itself started, if it is still running.
    await queryClient.invalidateQueries({ queryKey: openEncountersKey(gameId, playerId) }, { cancelRefetch: false });

    setDismissedTileIds(NONE_DISMISSED);
    setRefusal(null);
  }, [gameId, playerId, queryClient]);

  return {
    encounter,
    error: refusal != null && refusal.tileId === encounter?.campaignMapTileId ? refusal.message : null,
    isPending: makeContact.isPending || answer.isPending || attack.isPending,
    choose,
    dismiss,
    onForceStepped,
  };
}
