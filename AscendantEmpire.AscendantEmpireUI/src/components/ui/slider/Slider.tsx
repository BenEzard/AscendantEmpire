import { useCallback, useState, useEffect, useId, type ReactNode } from "react";
import SliderButton from "./SliderButton";
import SliderLockButton from "./SliderLockButton";
import { useSliderCollection } from "./SliderCollectionContext";

export type LockedState = "unlocked" | "locked" | "systemlocked" | "unlockable" | "systemlockedinvisible";

export interface SliderProps {
  id: number;
  code: string;
  icon?: ReactNode;
  label: string;
  /** Minimum value of the slider range. Defaults to 0. */
  minimumValue?: number;
  /** Maximum value of the slider range. Defaults to 100. */
  maximumValue?: number;
  /** Starting value within the range. Defaults to minimumValue. */
  initialValue?: number;
  onChange?: (value: number) => void;
  lockedState?: LockedState;
  /** Formats the value displayed on the slider button. Defaults to String(value). */
  formatLabel?: (value: number) => string;
  /** Rendered after the lock button within the slider row. Receives the current value. */
  trailing?: (value: number) => ReactNode;
}

const GROOVE_PADDING = 14; // px inset on each side so button never overlaps adjacent labels
const GROOVE_WIDTH = 200;
const LABEL_WIDTH = 110;
const ICON_WIDTH = 32;

// A native thumb's centre stops half a thumb short of the input's ends, so the input overhangs the groove to line up with SliderButton's travel.
const THUMB_WIDTH = 40; // matches SliderButton's w-10 and the native thumb's w-10 below
const NATIVE_INPUT_OVERHANG = THUMB_WIDTH / 2 - GROOVE_PADDING;

const NATIVE_INPUT_CLASS = [
  "peer absolute inset-y-0 m-0 h-full cursor-pointer appearance-none opacity-0 disabled:cursor-not-allowed",
  "[&::-webkit-slider-thumb]:h-7 [&::-webkit-slider-thumb]:w-10 [&::-webkit-slider-thumb]:appearance-none",
  "[&::-moz-range-thumb]:h-7 [&::-moz-range-thumb]:w-10 [&::-moz-range-thumb]:border-0",
  "[&:enabled::-webkit-slider-thumb]:cursor-grab [&:enabled:active::-webkit-slider-thumb]:cursor-grabbing",
  "[&:enabled::-moz-range-thumb]:cursor-grab [&:enabled:active::-moz-range-thumb]:cursor-grabbing",
].join(" ");

export default function Slider({
  id: _id,
  code: _code,
  icon,
  label,
  minimumValue = 0,
  maximumValue = 100,
  initialValue,
  onChange,
  lockedState = "unlocked",
  formatLabel,
  trailing,
}: SliderProps) {
  const id = useId();
  const collection = useSliderCollection();
  // Extract stable callbacks so they can be used as effect / memo deps without
  // causing re-runs every time the collection state changes (getEntry changes).
  const register = collection?.register;
  const unregister = collection?.unregister;
  const requestValueUpdate = collection?.requestValueUpdate;
  const requestLockToggle = collection?.requestLockToggle;

  // Internal state used when the slider is standalone (outside a SliderCollection).
  const [internalValue, setInternalValue] = useState(initialValue ?? minimumValue);
  const [internalLockState, setInternalLockState] = useState<LockedState>(lockedState);

  // Register with the collection once on mount; unregister on unmount.
  useEffect(() => {
    if (!register || !unregister) return;
    register(id, _id, _code, initialValue ?? minimumValue, lockedState);
    return () => unregister(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [register, unregister, id]); // initialValue / lockedState intentionally omitted — register once

  // Read current value and lock state from collection, falling back to internal state.
  const entry = collection?.getEntry(id);
  const value = entry?.value ?? internalValue;
  const lockState = entry?.lockState ?? internalLockState;

  const isLocked = lockState !== "unlocked" && lockState !== "unlockable";
  const trackWidth = GROOVE_WIDTH - GROOVE_PADDING * 2;
  const valueRange = maximumValue - minimumValue;
  const buttonLeft = GROOVE_PADDING + ((value - minimumValue) / valueRange) * trackWidth;
  const buttonLabel = formatLabel ? formatLabel(value) : String(value);

  const handleValueChange = (newValue: number) => {
    if (requestValueUpdate) {
      requestValueUpdate(id, newValue);
    } else {
      setInternalValue(newValue);
      onChange?.(newValue);
    }
  };

  const handleLockClick = useCallback(() => {
    if (lockState === "systemlocked" || lockState === "systemlockedinvisible" || lockState === "unlockable") return;
    if (requestLockToggle) {
      requestLockToggle(id);
    } else {
      setInternalLockState((prev) => (prev === "unlocked" ? "locked" : "unlocked"));
    }
  }, [requestLockToggle, id, lockState]);

  return (
    <div className="flex items-center gap-3">
      {/* Icon — always reserves fixed width so columns align when some rows have no icon */}
      <span className="flex shrink-0 items-center justify-center" style={{ width: ICON_WIDTH }}>
        {icon}
      </span>

      <span className="shrink-0 text-sm text-slate-600" style={{ width: LABEL_WIDTH }}>
        {label}
      </span>

      {/* Groove */}
      <div className="relative flex-shrink-0" style={{ width: GROOVE_WIDTH, height: 28 }}>
        {/* Track line — inset by GROOVE_PADDING so it aligns with button travel range */}
        <div className="absolute top-1/2 h-0.5 -translate-y-1/2 rounded-full bg-slate-400" style={{ left: GROOVE_PADDING, right: GROOVE_PADDING }} />
        {/* The real control, invisible: SliderButton draws its thumb. It must precede SliderButton, which reads its focus as a `peer`. */}
        <input
          type="range"
          min={minimumValue}
          max={maximumValue}
          step={1}
          value={value}
          disabled={isLocked}
          aria-label={label}
          aria-valuetext={buttonLabel}
          className={NATIVE_INPUT_CLASS}
          style={{ left: -NATIVE_INPUT_OVERHANG, width: GROOVE_WIDTH + NATIVE_INPUT_OVERHANG * 2 }}
          onChange={(e) => handleValueChange(Number(e.target.value))}
        />
        <SliderButton label={buttonLabel} leftPx={buttonLeft} locked={isLocked} />
      </div>

      <div className="flex items-center gap-1">
        {lockState !== "unlockable" && lockState !== "systemlockedinvisible" && (
          <SliderLockButton sliderLabel={label} state={lockState} onClick={handleLockClick} />
        )}
        {trailing?.(value)}
      </div>
    </div>
  );
}
