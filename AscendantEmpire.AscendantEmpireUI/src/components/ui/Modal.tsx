import { useEffect, useRef, type ReactNode } from "react";
import { createPortal } from "react-dom";

export interface ModalProps {
  open: boolean;
  title?: ReactNode;
  onClose: () => void;
  children: ReactNode;
  footer?: ReactNode;
  size?: "md" | "lg" | "xl";
  /**
   * Explicit max width for the panel (number = px). Overrides `size` when provided. The panel still
   * uses `w-full`, so it shrinks responsively on narrow viewports — this only caps how wide it grows.
   */
  width?: number | string;
  panelClassName?: string;
  /**
   * Caps the panel at the viewport height and scrolls the body between a fixed header and footer. Opt-in because a scrolling body
   * clips absolutely positioned dropdowns inside it.
   */
  scrollBody?: boolean;
}

const FOCUSABLE = [
  'a[href]',
  'button:not([disabled])',
  'input:not([disabled])',
  'select:not([disabled])',
  'textarea:not([disabled])',
  '[tabindex]:not([tabindex="-1"])',
].join(',');

function sizeClass(size: NonNullable<ModalProps["size"]>): string {
  switch (size) {
    case "xl":
      return "max-w-6xl";
    case "lg":
      return "max-w-4xl";
    case "md":
    default:
      return "max-w-2xl";
  }
}

export default function Modal({ open, title, onClose, children, footer, size = "md", width, panelClassName, scrollBody = false }: ModalProps) {
  const panelRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) return;

    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") onClose();
    };

    document.addEventListener("keydown", onKeyDown);
    return () => document.removeEventListener("keydown", onKeyDown);
  }, [open, onClose]);

  // Move focus into the dialog when it opens.
  useEffect(() => {
    if (!open || !panelRef.current) return;
    const first = panelRef.current.querySelector<HTMLElement>(FOCUSABLE);
    (first ?? panelRef.current).focus();
  }, [open]);

  if (!open) return null;

  return createPortal(
    <div className="fixed inset-0 z-(--z-modal) flex items-center justify-center p-4">
      <div className="absolute inset-0 bg-black/40" onMouseDown={onClose} />

      <div
        ref={panelRef}
        tabIndex={-1}
        // An explicit `width` wins over the `size` preset; otherwise fall back to the size's max-width class.
        className={["relative w-full", width == null ? sizeClass(size) : "", scrollBody ? "flex max-h-full flex-col" : "", "rounded-lg bg-white text-black shadow-xl outline-none", panelClassName ?? ""].filter(Boolean).join(" ")}
        style={width == null ? undefined : { maxWidth: typeof width === "number" ? `${width}px` : width }}
        onMouseDown={(e) => e.stopPropagation()}>
        <div className="flex flex-none items-center justify-between gap-3 border-b border-slate-200 px-4 py-3">
          <div className="text-base font-semibold">{title}</div>
          <button type="button" className="rounded-md px-2 py-1 text-slate-600 hover:bg-slate-100" aria-label="Close" onClick={onClose}>
            ×
          </button>
        </div>

        <div className={scrollBody ? "min-h-0 flex-1 overflow-y-auto px-4 py-3" : "px-4 py-3"}>{children}</div>

        {footer != null && <div className="flex flex-none items-center justify-end gap-2 border-t border-slate-200 px-4 py-3">{footer}</div>}
      </div>
    </div>,
    document.body,
  );
}
