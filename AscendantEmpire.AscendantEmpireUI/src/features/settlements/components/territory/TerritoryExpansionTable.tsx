import { EXPANSION_STATUS_LABELS, type ExpansionPick } from "./expansionOrder";

export interface TerritoryExpansionTableProps {
  order: readonly ExpansionPick[];
}

/**
 * The Expansion Plans section's table: each worked tile's coordinates beside its number, or Auto where the game chose it, and its status, an occupied tile's row filled
 * red as the Resources table fills it. The excluded tiles are listed under it.
 */
export default function TerritoryExpansionTable({ order }: TerritoryExpansionTableProps) {
  const worked = order.filter((pick) => pick.selection !== "Excluded");
  const excluded = order.filter((pick) => pick.selection === "Excluded");

  return (
    <div className="text-sm text-slate-700">
      <table aria-label="Expansion order">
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
          {worked.map((pick) => (
            <tr
              key={pick.tileKey}
              className={`border-b border-slate-100 ${pick.isOccupied ? "bg-red-300" : ""}`}
              data-tile-key={pick.tileKey}
              data-occupied={pick.isOccupied ? "true" : undefined}>
              <td className="px-2 py-1 tabular-nums">
                {pick.x}, {pick.y}
              </td>
              <td className="px-2 py-1 text-right tabular-nums">{pick.number ?? "Auto"}</td>
              <td className="px-2 py-1">{EXPANSION_STATUS_LABELS[pick.status]}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {excluded.length > 0 ? (
        <div className="px-2 pt-3">
          <h3 id="excluded-tiles-heading">Not used</h3>
          <ul aria-labelledby="excluded-tiles-heading">
            {excluded.map((pick) => (
              <li key={pick.tileKey} className="py-0.5 tabular-nums">
                {pick.x}, {pick.y}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </div>
  );
}
