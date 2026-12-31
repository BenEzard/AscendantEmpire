import type { ReactNode } from "react";

export interface SidePanelButtonProps {
  label: string;
  icon: ReactNode;
  /** Shown as a badge. Left out for a tab that counts nothing. */
  count?: number;
  topPx: number;
  onClick: () => void;
}

export default function SidePanelButton({ label, icon, count, topPx, onClick }: SidePanelButtonProps) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-label={count == null ? label : `${label} (${count})`}
      className={[
        "fixed z-(--z-hud)",
        "right-3",
        "rounded-full",
        "bg-[var(--bs-secondary)] text-white",
        "shadow-xl",
        "w-11 h-11",
        "flex items-center justify-center",
        "hover:opacity-90",
        "focus:outline-none focus-visible:ring-2 focus-visible:ring-offset-2 focus-visible:ring-slate-400",
      ].join(" ")}
      style={{ top: topPx }}>
      <span className="relative">
        {icon}
        {count != null && (
          <span
            className={[
              "absolute",
              "-top-2 -right-3",
              "min-w-5 h-5",
              "px-1",
              "rounded-full",
              "bg-[var(--bs-danger)] text-white",
              "text-[11px]",
              "flex items-center justify-center",
            ].join(" ")}>
            {count}
          </span>
        )}
      </span>
    </button>
  );
}
