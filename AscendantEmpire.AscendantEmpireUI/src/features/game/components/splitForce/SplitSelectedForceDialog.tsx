import { Alert, Modal, Spinner } from "@/components/ui";
import { describeSplit } from "@/features/game/hooks/useSplitForce";

import SplitForceDialog from "./SplitForceDialog";
import SplitFormationsDialog, { type FieldedUnit } from "./SplitFormationsDialog";
import type { BattlePiece } from "./splitFormationsModel";
import type { SplitGround } from "./splitLocations";
import { useDivisibleUnits } from "./useDivisibleUnits";

export interface SplitSelectedForceDialogProps {
  /** Every unit of the Force being split. Null closes the dialog. */
  units: readonly FieldedUnit[] | null;
  /** The name of the Force being split, for the title. Undefined while the dialog is closed. */
  forceName: string | undefined;
  /** Given when a Force is being divided for its battle. See `SplitFormationsDialog`. */
  battlePieces?: readonly BattlePiece[];
  /** Given when the Force is already on the battle map. See `SplitFormationsDialog`. */
  ground?: SplitGround;
  gameId: number | undefined;
  playerId: number | undefined;
  onClose: () => void;
  /** Called once the split has happened, with a message to tell the player so. */
  onSplit?: (message: string) => void;
  /** Called once a split on the battle map has happened, with the battle ids of the part that stayed. */
  onSplitOnMap?: (stayingBattleUnitIds: number[]) => void;
}

/** Opens the dialog that suits the Force: a row of groups for an unled unit by itself, and a tree of formations for anything else. */
export default function SplitSelectedForceDialog({ units, ...props }: SplitSelectedForceDialogProps) {
  return units == null || units.length === 0 ? null : <OpenSplitDialog units={units} {...props} />;
}

function OpenSplitDialog({
  units,
  forceName,
  battlePieces,
  ground,
  gameId,
  playerId,
  onClose,
  onSplit,
  onSplitOnMap,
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
      forceName={forceName}
      battlePieces={battlePieces}
      ground={ground}
      gameId={gameId}
      playerId={playerId}
      onClose={onClose}
      onSplit={onSplit}
      onSplitOnMap={onSplitOnMap}
    />
  );
}
