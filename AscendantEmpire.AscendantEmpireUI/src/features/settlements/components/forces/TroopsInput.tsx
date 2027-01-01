import { useState, type KeyboardEvent } from "react";

import { largestSizeWithin } from "./forceOrganisation";

export interface TroopsInputProps {
  /** The sizes that may be chosen, smallest first. Empty when there are none yet. */
  forceSizes: readonly number[];
  /** One of `forceSizes`, unless that is empty. */
  troops: number;
  onTroopsChange: (troops: number) => void;
}

/** The slider stops here so that small Forces stay easy to pick. Larger ones are typed. */
const SLIDER_MAX_TROOPS = 2_000;

/**
 * How many troops to recruit: a textbox for any legal size, and a slider for the smaller ones.
 *
 * A typed number applies on Enter or on leaving the box, rounded down to a legal size. Any difference is pointed out while it is still being typed, because
 * pressing Recruit straight from the box applies the number and sends it at once.
 */
export default function TroopsInput({ forceSizes, troops, onTroopsChange }: TroopsInputProps) {
  // Null unless the player is typing.
  const [draft, setDraft] = useState<string | null>(null);
  // Kept so that the warning outlasts the typing. Null once the slider is used.
  const [appliedText, setAppliedText] = useState<string | null>(null);

  const hasSizes = forceSizes.length > 0;
  const formattedTroops = formatTroops(troops);
  const warning = hasSizes ? describeDifference(draft ?? appliedText ?? "", forceSizes, troops) : null;
  const sliderSizes = forceSizes.filter((size) => size <= SLIDER_MAX_TROOPS);
  const sliderIndex = Math.max(sliderSizes.filter((size) => size <= troops).length - 1, 0);

  function applyDraft() {
    if (draft == null) {
      return;
    }

    const typedTroops = parseTroops(draft);

    if (typedTroops != null) {
      onTroopsChange(largestSizeWithin(forceSizes, typedTroops));
    }

    setAppliedText(draft);
    setDraft(null);
  }

  function handleSliderChange(index: number) {
    setAppliedText(null);
    onTroopsChange(sliderSizes[index]);
  }

  function handleKeyDown(event: KeyboardEvent) {
    if (event.key === "Enter") {
      applyDraft();
    } else if (event.key === "Escape" && draft != null) {
      // The dialog would otherwise close.
      event.stopPropagation();
      setDraft(null);
    }
  }

  return (
    <div className="flex items-center gap-3">
      <span role="status" className="text-sm text-amber-700">
        {warning}
      </span>
      {/* Notched by size rather than counted in troops, so that only legal sizes can be picked. */}
      <input
        type="range"
        className="w-60 shrink-0 disabled:opacity-50"
        aria-label="Troops"
        aria-valuetext={hasSizes ? `${formattedTroops} troops` : "—"}
        min={0}
        max={Math.max(sliderSizes.length - 1, 0)}
        value={sliderIndex}
        disabled={sliderSizes.length < 2}
        onChange={(event) => handleSliderChange(Number(event.target.value))}
      />
      <input
        type="text"
        inputMode="numeric"
        autoComplete="off"
        className="w-20 shrink-0 rounded-md border border-slate-300 px-2 py-1 text-right text-sm tabular-nums disabled:bg-slate-100 disabled:text-slate-400"
        aria-label="Number of troops"
        value={draft ?? (hasSizes ? formattedTroops : "—")}
        disabled={forceSizes.length < 2}
        onChange={(event) => setDraft(event.target.value)}
        onBlur={applyDraft}
        onKeyDown={handleKeyDown}
      />
      <span className="shrink-0 text-sm text-slate-700" aria-hidden>
        troops
      </span>
    </div>
  );
}

/** Why the Force will not have the number of troops typed, or null when it will. */
function describeDifference(text: string, forceSizes: readonly number[], troops: number): string | null {
  if (text.trim() === "") {
    return null;
  }

  const typedTroops = parseTroops(text);

  if (typedTroops == null) {
    return `That is not a whole number, so the size stays at ${formatTroops(troops)}.`;
  }

  const size = largestSizeWithin(forceSizes, typedTroops);

  if (size === typedTroops) {
    return null;
  }

  if (typedTroops < size) {
    return `Too few. The fewest you can recruit is ${formatTroops(size)}.`;
  }

  return size === forceSizes.at(-1)
    ? `Too many. The most you can recruit is ${formatTroops(size)}.`
    : `Sizes are multiples of ${formatTroops(forceSizes[0])}, so this will be ${formatTroops(size)}.`;
}

function formatTroops(troops: number): string {
  return troops.toLocaleString("en-US");
}

/** Null when the text is not a whole number. */
function parseTroops(text: string): number | null {
  const digits = text.replace(/[,\s]/g, "");

  return /^\d+$/.test(digits) ? Number(digits) : null;
}
