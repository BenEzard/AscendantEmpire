import { useCallback, useEffect, useRef, type PointerEvent } from "react";

const HOLD_DELAY_MS = 350;

/** Tells holding a tile apart from clicking it. One instance serves any number of tiles, as only one is pressed at a time. */
export function useHoldGesture() {
  const timerRef = useRef<number | null>(null);
  const wasHeldRef = useRef(false);

  const cancelHold = useCallback(() => {
    if (timerRef.current != null) {
      window.clearTimeout(timerRef.current);
      timerRef.current = null;
    }
  }, []);

  useEffect(() => cancelHold, [cancelHold]);

  /** Call on every pointer down, without `onHold` where holding does nothing. */
  const startHold = useCallback(
    (event: PointerEvent, onHold?: () => void) => {
      wasHeldRef.current = false;
      cancelHold();

      // Touch and pen both report button 0, so this leaves out only right and middle clicks.
      if (!onHold || event.button !== 0) {
        return;
      }

      timerRef.current = window.setTimeout(() => {
        wasHeldRef.current = true;
        timerRef.current = null;
        onHold();
      }, HOLD_DELAY_MS);
    },
    [cancelHold],
  );

  /** Whether the click now arriving is only the end of a hold. Answers true once per hold. */
  const consumeHold = useCallback(() => {
    const wasHeld = wasHeldRef.current;
    wasHeldRef.current = false;

    return wasHeld;
  }, []);

  return { startHold, cancelHold, consumeHold };
}
