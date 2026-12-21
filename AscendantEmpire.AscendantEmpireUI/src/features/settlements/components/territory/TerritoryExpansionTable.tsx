import type { ExpansionStatus } from "@/features/settlements/api/settlementExpansionOrderApi";

import type { ExpansionPick } from "./expansionOrder";

const STATUS_LABELS: Record<ExpansionStatus, string> = {
  Planned: "Planned",
  PartiallyHarvested: "Partially Harvested",
  Harvested: "Harvested",
};

export interface TerritoryExpansionTableProps {
  order: readonly ExpansionPick[];
}

/**
 * The Expansion Plans section's table: each numbered tile's coordinates beside its number and status, in number order, an occupied tile's row filled red as the Resources
 * table fills it.
 */
export default function TerritoryExpansionTable({ order }: TerritoryExpansionTableProps) {
  return (
    <table className="text-sm text-slate-700" aria-label="Expansion order">
      <thead>
        <tr className="border-b border-slate-300">
          <th scope="col" className="px-2 py-1 text-left font-normal">
            Coord
          </th>
          <th scope="col" className="px-2 py-1 text-right font-normal">
            Order
          </th>
          <th scope="col" className="px-2 py-1 text-left font-normal">
            Status
          </th>
        </tr>
      </thead>
      <tbody>
        {order.map((pick) => (
          <tr
            key={pick.tileKey}
            className={`border-b border-slate-100 ${pick.isOccupied ? "bg-red-300" : ""}`}
            data-tile-key={pick.tileKey}
            data-occupied={pick.isOccupied ? "true" : undefined}>
            <td className="px-2 py-1 tabular-nums">
              {pick.x}, {pick.y}
            </td>
            <td className="px-2 py-1 text-right tabular-nums">{pick.number}</td>
            <td className="px-2 py-1">{STATUS_LABELS[pick.status]}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
