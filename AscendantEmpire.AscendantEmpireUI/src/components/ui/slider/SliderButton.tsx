interface SliderButtonProps {
  label: string; // formatted value displayed on the button
  leftPx: number; // computed pixel offset from groove left edge
  locked?: boolean;
}

/** The drawn thumb. Purely visual: Slider's native range input, its preceding `peer`, takes the pointer, keyboard and focus. */
export default function SliderButton({ label, leftPx, locked = false }: SliderButtonProps) {
  return (
    <div
      aria-hidden="true"
      className={`pointer-events-none absolute top-1/2 z-10 w-10 -translate-x-1/2 -translate-y-1/2 select-none rounded py-0.5 text-center text-xs font-semibold whitespace-nowrap text-white peer-focus-visible:ring-2 peer-focus-visible:ring-slate-900 peer-focus-visible:ring-offset-2 ${
        locked ? "bg-slate-400" : "bg-slate-700"
      }`}
      style={{ left: leftPx }}>
      {label}
    </div>
  );
}
