import { useState } from "react";
import { inputClass } from "@/components/ui";

interface NumberBoxProps {
  label: string;
  value: number;
  onChange: (value: number) => void;
  isWhole?: boolean;
  min?: number;
  max?: number;
  className?: string;
}

/** A number input that reports only complete numbers, and goes back to the last one if it is left empty or half typed. */
export default function NumberBox({ label, value, onChange, isWhole = false, min, max, className = "" }: NumberBoxProps) {
  const [draft, setDraft] = useState<string | null>(null);

  function handleChange(text: string) {
    const parsed = Number(text);
    setDraft(text);

    if (text !== "" && Number.isFinite(parsed) && (!isWhole || Number.isInteger(parsed))) {
      onChange(parsed);
    }
  }

  return (
    <input
      type="number"
      aria-label={label}
      className={`${inputClass} ${className}`}
      value={draft ?? value}
      step={isWhole ? 1 : "any"}
      min={min}
      max={max}
      onChange={(event) => handleChange(event.target.value)}
      onBlur={() => setDraft(null)}
    />
  );
}
