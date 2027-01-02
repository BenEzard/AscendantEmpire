import type { MovementMode } from "@/types/map/MovementMode";
import { useMovementModeOptionsQuery, useSetMovementModeMutation } from "../../hooks/useMovementMode";
import MovementModePicker from "./MovementModePicker";

interface SelectedForceMovementModePickerProps {
  gameId: number | undefined;
  playerId: number | undefined;
  selectedForceIds: readonly number[];
  movementModeByForceId: ReadonlyMap<number, MovementMode>;
  onClose: () => void;
}

/** The Movement Mode picker for the forces selected on the campaign map. */
export default function SelectedForceMovementModePicker({
  gameId,
  playerId,
  selectedForceIds,
  movementModeByForceId,
  onClose,
}: SelectedForceMovementModePickerProps) {
  const options = useMovementModeOptionsQuery(selectedForceIds);
  const setMode = useSetMovementModeMutation(gameId, playerId, { onSuccess: onClose });

  const modes = new Set(selectedForceIds.map((id) => movementModeByForceId.get(id)));
  const currentMode = modes.size === 1 ? ([...modes][0] ?? null) : null;
  const failure = setMode.error ?? options.error;

  return (
    <MovementModePicker
      currentMode={currentMode}
      stealthRefusal={options.data?.stealthRefusal}
      isStealthDelayed={options.data?.isStealthDelayed}
      busy={options.isLoading || setMode.isPending}
      error={failure?.message}
      onChoose={(movementMode) => setMode.mutate({ unitInstanceIds: selectedForceIds, movementMode })}
      onClose={onClose}
    />
  );
}
