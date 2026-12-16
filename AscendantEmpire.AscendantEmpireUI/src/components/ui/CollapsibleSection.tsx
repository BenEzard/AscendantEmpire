import { useId, useState, type ReactNode } from "react";
import { FaChevronDown, FaChevronRight } from "react-icons/fa";

export interface CollapsibleSectionProps {
  title: string;
  children: ReactNode;
  /** Whether it starts open. Open unless said otherwise. */
  defaultOpen?: boolean;
  className?: string;
}

/**
 * A titled section the player can fold away, for a page with more on it than they always want to see.
 *
 * The title is the toggle. Folded content is unmounted rather than hidden, so nothing inside it lays out while it is closed.
 */
export default function CollapsibleSection({ title, children, defaultOpen = true, className }: CollapsibleSectionProps) {
  const [isOpen, setIsOpen] = useState(defaultOpen);
  const contentId = useId();

  return (
    <section className={["rounded border border-slate-200", className].filter(Boolean).join(" ")} aria-label={title}>
      <button
        type="button"
        className="flex w-full items-center gap-2 px-2 py-1.5 text-left text-sm font-semibold text-slate-800 hover:bg-slate-50"
        aria-expanded={isOpen}
        aria-controls={contentId}
        onClick={() => setIsOpen((open) => !open)}>
        {isOpen ? <FaChevronDown aria-hidden size={10} /> : <FaChevronRight aria-hidden size={10} />}
        {title}
      </button>
      {isOpen ? (
        <div id={contentId} className="border-t border-slate-200 p-2">
          {children}
        </div>
      ) : null}
    </section>
  );
}
