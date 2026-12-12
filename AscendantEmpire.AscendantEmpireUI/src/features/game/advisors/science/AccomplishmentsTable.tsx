import { useMemo, useState } from "react";

import type { DiscoveredTechnology } from "./scienceApi";

type SortColumn = "name" | "round";
type SortDirection = "asc" | "desc";

/** The direction each column starts in when it is chosen: names A to Z, rounds newest first. */
const INITIAL_DIRECTION: Record<SortColumn, SortDirection> = { name: "asc", round: "desc" };

/** The name tie-break sits outside the direction, so one round's technologies read A to Z whichever way the rounds run. */
function compareTechnologies(first: DiscoveredTechnology, second: DiscoveredTechnology, column: SortColumn, direction: SortDirection): number {
  const sign = direction === "asc" ? 1 : -1;
  const byName = first.displayName.localeCompare(second.displayName);

  if (column === "name") {
    return byName * sign;
  }

  return (first.discoveredOnRound - second.discoveredOnRound) * sign || byName;
}

interface SortableHeaderProps {
  label: string;
  /** The direction this column is sorted in, or null when another column is the active one. */
  direction: SortDirection | null;
  onSort: () => void;
  className?: string;
}

function SortableHeader({ label, direction, onSort, className = "" }: SortableHeaderProps) {
  const ariaSort = direction === null ? undefined : direction === "asc" ? "ascending" : "descending";

  return (
    <th aria-sort={ariaSort} className={`border-b border-slate-200 px-3 py-1.5 font-medium ${className}`}>
      <button type="button" className="inline-flex items-center gap-1 hover:text-slate-900" onClick={onSort}>
        {label}
        {direction !== null && <span aria-hidden>{direction === "asc" ? "▲" : "▼"}</span>}
      </button>
    </th>
  );
}

export interface AccomplishmentsTableProps {
  technologies: DiscoveredTechnology[];
}

/** Every technology the player has discovered and the round it was discovered in, sortable by either column. */
export default function AccomplishmentsTable({ technologies }: AccomplishmentsTableProps) {
  const [sort, setSort] = useState<{ column: SortColumn; direction: SortDirection }>({ column: "name", direction: INITIAL_DIRECTION.name });

  const sorted = useMemo(
    () => [...technologies].sort((first, second) => compareTechnologies(first, second, sort.column, sort.direction)),
    [technologies, sort],
  );

  const sortBy = (column: SortColumn) => {
    setSort((current) => {
      if (current.column !== column) {
        return { column, direction: INITIAL_DIRECTION[column] };
      }

      return { column, direction: current.direction === "asc" ? "desc" : "asc" };
    });
  };

  const directionOf = (column: SortColumn) => (sort.column === column ? sort.direction : null);

  if (technologies.length === 0) {
    return (
      <p className="p-4 text-sm text-slate-500" data-testid="accomplishments-empty">
        You have not discovered any technologies yet.
      </p>
    );
  }

  return (
    // Capped so a round stays close to its name. Separate borders, because a collapsed header border scrolls away from a sticky header.
    <table className="w-full max-w-2xl border-separate border-spacing-0 text-sm" data-testid="accomplishments-table">
      <thead className="sticky top-0 bg-slate-50 text-left text-xs text-slate-600">
        <tr>
          <SortableHeader label="Technology" direction={directionOf("name")} onSort={() => sortBy("name")} />
          <SortableHeader label="Round discovered" direction={directionOf("round")} onSort={() => sortBy("round")} className="w-40 whitespace-nowrap" />
        </tr>
      </thead>
      <tbody>
        {sorted.map((technology) => (
          <tr key={technology.technologyId} data-testid={`accomplishment-${technology.technologyId}`}>
            <td className="border-b border-slate-100 px-3 py-1.5 [overflow-wrap:anywhere]">{technology.displayName}</td>
            <td className="border-b border-slate-100 px-3 py-1.5">{technology.discoveredOnRound}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
