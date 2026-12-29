import { useState } from "react";
import { Button } from "@/components/ui";
import type { CurrentBattleTurn } from "@/features/game/api/turnApi";
import { battleTurnKey, useEndBattleTurnMutation } from "@/features/game/hooks/useBattleTurn";
import type { ToastVariant } from "@/hooks/useToast";
import { apiErrorMessages } from "@/util/apiErrors";

const PRESS_AGAIN = "Press End Battle Turn again to end anyway.";

interface BattleTurnControlsProps {
  gameId: number | undefined;
  playerId: number | undefined;
  battleId: number;
  turn: CurrentBattleTurn;
  hasForcesToDeploy: boolean;
  /** Whether an order is still being carried out, so the turn should not end under it. */
  isOrderPending: boolean;
  openToast: (message: string, variant?: ToastVariant) => void;
}

/** Whose battle turn it is, and the button that ends the player's own. */
export default function BattleTurnControls({ gameId, playerId, battleId, turn, hasForcesToDeploy, isOrderPending, openToast }: BattleTurnControlsProps) {
  /** The turn the player has been warned about, so that the next press ends it. A later turn is warned about afresh. */
  const [warnedTurnKey, setWarnedTurnKey] = useState<string | null>(null);
  const turnKey = battleTurnKey(turn);

  const { mutate: endTurn, isPending } = useEndBattleTurnMutation(gameId, playerId, battleId, {
    onSuccess: ({ turnEnded, possibleActions }) => {
      if (turnEnded) {
        openToast("Battle turn ended.", "success");
        return;
      }

      setWarnedTurnKey(turnKey);
      openToast(`${possibleActions.length === 1 ? "One unit" : `${possibleActions.length} units`} can still move. ${PRESS_AGAIN}`, "warning");
    },
    onError: (error) => openToast(apiErrorMessages(error).join(" "), "danger"),
  });

  const handleClick = () => {
    const isWarned = warnedTurnKey === turnKey;

    // The server does not check for these, and would end the turn if nothing on the map can move.
    if (hasForcesToDeploy && !isWarned) {
      setWarnedTurnKey(turnKey);
      openToast(`You still have forces to deploy. ${PRESS_AGAIN}`, "warning");
      return;
    }

    endTurn(isWarned);
  };

  return (
    <div className="ml-auto flex items-center gap-3">
      <span className="text-sm">
        {`Round ${turn.roundNumber}: ${turn.isYourTurn ? "your" : `${turn.factionName}'s`} battle turn`}
      </span>
      <Button variant="primary" disabled={!turn.isYourTurn || isPending || isOrderPending} onClick={handleClick}>
        End Battle Turn
      </Button>
    </div>
  );
}
