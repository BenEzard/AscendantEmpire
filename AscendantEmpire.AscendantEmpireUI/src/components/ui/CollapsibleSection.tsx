import { useId, useState, type ReactNode } from "react";
import { FaChevronDown, FaChevronRight } from "react-icons/fa";

export interface CollapsibleSectionProps {
  title: string;
  children: ReactNode;
  /** Whether it starts open. Open unless said otherwise. */
  defaultOpen?: boolean;
  /** Set to control it from outside, as a group where only one section is open does; `defaultOpen` is then ignored. */
  isOpen?: boolean;
  /** Called when the title is clicked. Required to make a controlled section respond. */
  onToggle?: () => void;
  /** Stretches it, while open, over the height left in a flex column, scrolling its content within. */
  fillHeight?: boolean;
  className?: string;
}

/**
 * A titled section the player can fold away, for a page with more on it than they always want to see.
 *
 * The title is the toggle. Folded content is unmounted rather than hidden, so nothing inside it lays out while it is closed.
 */
export default function CollapsibleSection({
  title,
  children,
  defaultOpen = true,
  isOpen: controlledIsOpen,
  onToggle,
  fillHeight = false,
  className,
}: CollapsibleSectionProps) {
  const [uncontrolledIsOpen, setUncontrolledIsOpen] = useState(defaultOpen);
  const isOpen = controlledIsOpen ?? uncontrolledIsOpen;
  const isFilling = fillHeight && isOpen;
  const contentId = useId();

  function toggle() {
    if (controlledIsOpen == null) {
      setUncontrolledIsOpen((open) => !open);
    }

    onToggle?.();
  }

  return (
    <section
      className={["rounded border border-slate-200", isFilling ? "flex min-h-0 flex-1 flex-col" : "", className].filter(Boolean).join(" ")}
      aria-label={title}>
      <button
        type="button"
        className="flex w-full items-center gap-2 px-2 py-1.5 text-left bg-slate-100 text-sm font-semibold text-slate-800 hover:bg-slate-200"
        aria-expanded={isOpen}
        aria-controls={contentId}
        onClick={toggle}>
        {isOpen ? <FaChevronDown aria-hidden size={10} /> : <FaChevronRight aria-hidden size={10} />}
        {title}
      </button>
      {isOpen ? (
        <div id={contentId} className={`border-t border-slate-200 p-2 ${isFilling ? "min-h-0 flex-1 overflow-y-auto" : ""}`}>
          {children}
        </div>
      ) : null}
    </section>
  );
}
