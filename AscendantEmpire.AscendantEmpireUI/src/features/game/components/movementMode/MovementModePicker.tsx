import { useEffect, useRef } from "react";
import type { MovementMode } from "@/types/map/MovementMode";
import { MOVEMENT_MODE_PRESENTATION, MOVEMENT_MODES } from "./movementModes";

export interface MovementModePickerProps {
  /** Null when the selected forces are in different modes, so none is marked. */
  currentMode: MovementMode | null;
  /** Why Stealth can't be chosen, which disables it. */
  stealthRefusal?: string | null;
  /** Whether a selected force has already acted more visibly, so Stealth won't hide it until its next turn. */
  isStealthDelayed?: boolean;
  /** Disables every mode, while the options load or an order is under way. */
  busy?: boolean;
  error?: string | null;
  onChoose: (mode: MovementMode) => void;
  onClose: () => void;
}

/** The popover that lists the four Movement Modes. Knows nothing of which map it is on, or how a choice is sent. */
export default function MovementModePicker({
  currentMode,
  stealthRefusal,
  isStealthDelayed = false,
  busy = false,
  error,
  onChoose,
  onClose,
}: MovementModePickerProps) {
  const rootRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    const onPointerDown = (event: PointerEvent) => {
      const target = event.target;

      // The toolbar's own button toggles the picker, so closing here as well would reopen it.
      if (target instanceof Element && (rootRef.current?.contains(target) || target.closest(".command-toolbox"))) {
        return;
      }

      onClose();
    };

    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        onClose();
      }
    };

    document.addEventListener("pointerdown", onPointerDown, { capture: true });
    document.addEventListener("keydown", onKeyDown);

    return () => {
      document.removeEventListener("pointerdown", onPointerDown, { capture: true });
      document.removeEventListener("keydown", onKeyDown);
    };
  }, [onClose]);

  return (
    <div ref={rootRef} className="movement-mode-picker" role="group" aria-label="Movement Mode">
      {MOVEMENT_MODES.map((mode) => {
        const { label, icon, stepCost, beingSeen, spotting } = MOVEMENT_MODE_PRESENTATION[mode];
        const isCurrent = mode === currentMode;
        const refusal = mode === "Stealth" ? stealthRefusal : null;

        return (
          <button
            key={mode}
            type="button"
            className="movement-mode-picker__mode"
            aria-pressed={isCurrent}
            disabled={busy || refusal != null}
            onClick={() => (isCurrent ? onClose() : onChoose(mode))}>
            <span className="movement-mode-picker__icon" aria-hidden>
              {icon}
            </span>
            <span>
              <strong>{label}</strong>
              <span className="movement-mode-picker__effects">{[stepCost, beingSeen, spotting].join(" · ")}</span>
              {refusal != null && <span className="movement-mode-picker__note">{refusal}</span>}
              {mode === "Stealth" && refusal == null && isStealthDelayed && (
                <span className="movement-mode-picker__note">
                  Already acted in a more visible mode, so Stealth won't hide it until its next turn. Its steps cost the extra point straight away.
                </span>
              )}
            </span>
          </button>
        );
      })}
      {error != null && (
        <p role="alert" className="movement-mode-picker__error">
          {error}
        </p>
      )}
    </div>
  );
}
