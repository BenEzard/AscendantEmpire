import { FaXmark } from "react-icons/fa6";

import { Tooltip } from "@/components/ui";

import HierarchyNodeCard from "./HierarchyNodeCard";
import type { ForceNode } from "./hierarchyTree";

export interface ForceSummaryProps {
  /** The Command's Forces, in the order they were added. */
  forces: readonly ForceNode[];
  onRemove: (forceId: number) => void;
  /** True while the Command is being sent, when a change would come too late to count. */
  isLocked: boolean;
}

/** A row of cards, one for each Force in the Command, from which any of them can be taken out again. */
export default function ForceSummary({ forces, onRemove, isLocked }:ForceSummaryProps) {
  return (
    <ul className="flex flex-none gap-2 overflow-x-auto border-b border-slate-200 pb-2" aria-label="Forces in this Command">
      {forces.map((force) => (
        <li key={force.forceId} className="relative flex-none">
          <HierarchyNodeCard node={force} />
          <Tooltip content="Remove" className="absolute right-0.5 top-0.5">
            <button
              type="button"
              className="flex h-4 w-4 items-center justify-center rounded text-slate-400 hover:bg-red-100 hover:text-red-700 focus:outline-none focus-visible:ring-2 focus-visible:ring-slate-400 disabled:pointer-events-none disabled:opacity-40"
              aria-label={`Remove ${force.label}`}
              disabled={isLocked}
              onClick={() => onRemove(force.forceId)}>
              <FaXmark aria-hidden size={12} />
            </button>
          </Tooltip>
        </li>
      ))}
    </ul>
  );
}
