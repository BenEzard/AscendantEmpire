import { useId } from "react";
import { Alert, Button, Modal, type ButtonVariant } from "@/components/ui";
import { nameOfPeople } from "@/features/game/unknownPeople";
import type { Encounter, EncounterOption } from "../api/encountersApi";

export interface EncounterDialogProps {
  /** The encounter to decide about. Null closes the dialog. */
  encounter: Encounter | null;
  factionNameByPlayerId: ReadonlyMap<number, string>;
  onChoose: (option: EncounterOption) => void;
  /** Closed without choosing, which answers nothing. */
  onDismiss: () => void;
  isPending: boolean;
  /** Why the last choice was refused. */
  error: string | null;
}

const OPTION_PRESENTATION: Record<EncounterOption, { label: string; variant: ButtonVariant }> = {
  MakeContact: { label: "Make Contact", variant: "primary" },
  Attack: { label: "Attack", variant: "danger" },
  RemainHidden: { label: "Remain Hidden", variant: "secondary" },
  LeaveBe: { label: "Leave Be", variant: "secondary" },
};

/** Asks what to do about enemies discovered on a tile the player's own forces are standing on. */
export default function EncounterDialog({ encounter, factionNameByPlayerId, onChoose, onDismiss, isPending, error }: EncounterDialogProps) {
  const attackReasonId = useId();

  if (encounter == null) {
    return null;
  }

  // Unmet peoples share one name, so they are named once and never counted.
  const names = [...new Set(encounter.enemyPlayerIds.map((playerId) => nameOfPeople(playerId, factionNameByPlayerId)))];
  const cannotAttack = encounter.options.includes("Attack") && encounter.attackingUnitInstanceIds.length === 0;

  return (
    <Modal
      open
      title={`You have discovered ${names.join(" and ")}`}
      onClose={onDismiss}
      footer={encounter.options.map((option) => {
        const isBlocked = option === "Attack" && cannotAttack;

        return (
          <Button
            key={option}
            variant={OPTION_PRESENTATION[option].variant}
            disabled={isPending || isBlocked}
            aria-describedby={isBlocked ? attackReasonId : undefined}
            onClick={() => onChoose(option)}>
            {OPTION_PRESENTATION[option].label}
          </Button>
        );
      })}>
      {error != null && (
        <div role="alert" className="mb-3">
          <Alert variant="danger">{error}</Alert>
        </div>
      )}

      <div className="flex flex-col gap-2 text-sm text-slate-700">
        <p>
          They share a tile with your forces at ({encounter.xCoord}, {encounter.yCoord}).
        </p>
        <p>{encounter.isSpottedByEnemy ? "They have seen you." : "They have not seen you."}</p>
        {cannotAttack && <p id={attackReasonId}>Your forces here are building, so they cannot attack.</p>}
      </div>
    </Modal>
  );
}
