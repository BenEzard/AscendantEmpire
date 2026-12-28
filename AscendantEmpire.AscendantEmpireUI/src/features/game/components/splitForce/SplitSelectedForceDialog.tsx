import { Alert, Modal, Spinner } from "@/components/ui";
import { describeSplit } from "@/features/game/hooks/useSplitForce";

import SplitForceDialog from "./SplitForceDialog";
import SplitFormationsDialog, { type FieldedUnit } from "./SplitFormationsDialog";
import type { BattlePiece } from "./splitFormationsModel";
import { useDivisibleUnits } from "./useDivisibleUnits";

export interface SplitSelectedForceDialogProps {
  /** Every unit of the Force being split. Null closes the dialog. */
  units: readonly FieldedUnit[] | null;
  /** Given when a Force is being divided for its battle. See `SplitFormationsDialog`. */
  battlePieces?: readonly BattlePiece[];
  gameId: number | undefined;
  playerId: number | undefined;
  onClose: () => void;
  /** Called once the split has happened, with a message to tell the player so. */
  onSplit?: (message: string) => void;
}

/** Opens the dialog that suits the Force: a row of groups for an unled unit by itself, and a tree of formations for anything else. */
export default function SplitSelectedForceDialog({ units, ...props }: SplitSelectedForceDialogProps) {
  return units == null || units.length === 0 ? null : <OpenSplitDialog units={units} {...props} />;
}

function OpenSplitDialog({
  units,
  battlePieces,
  gameId,
  playerId,
  onClose,
  onSplit,
}: SplitSelectedForceDialogProps & { units: readonly FieldedUnit[] }) {
  const { divisibleUnits, isLoading } = useDivisibleUnits(gameId, playerId, units);

  if (divisibleUnits.length < units.length) {
    return (
      <Modal open title="Split Force" onClose={onClose} size="lg" panelClassName="thick-border-modal">
        {isLoading ? <Spinner /> : <Alert variant="danger">This force's organisation could not be loaded.</Alert>}
      </Modal>
    );
  }

  const [{ unit, template, organisation }] = divisibleUnits;

  if (battlePieces == null && divisibleUnits.length === 1 && organisation.kind === "unled") {
    return (
      <SplitForceDialog
        show
        gameId={gameId}
        playerId={playerId}
        forceId={unit.id}
        unitImageSrc={template.imageSrc}
        onClose={onClose}
        onSplit={(result) => onSplit?.(describeSplit(result))}
      />
    );
  }

  return (
    <SplitFormationsDialog
      units={divisibleUnits}
      battlePieces={battlePieces}
      gameId={gameId}
      playerId={playerId}
      onClose={onClose}
      onSplit={onSplit}
    />
  );
}
