import AssetIconImage from "@/components/assets/AssetIconImage";
import Tooltip from "@/components/ui/Tooltip";
import { formatCompactAmount, formatEstimatedAmount } from "@/util/number";

import type { ResourceCell, ResourceColumn, ResourceRow, ResourceTable } from "./resourceTableModel";

const HEADER_ICON_PX = 20;

export interface TerritoryResourceTableProps {
  table: ResourceTable;
  /** The row to highlight, by its tile's `"x,y"`: the tile the mouse is over in the grid. */
  highlightedTileKey: string | null;
}

/** An occupied row keeps its red fill even under the mouse, so the occupation is never masked by the hover highlight. */
function rowBackground(row: ResourceRow, highlightedTileKey: string | null): string {
  if (row.isOccupied) {
    return "bg-red-300";
  }

  return row.tileKey === highlightedTileKey ? "bg-amber-100" : "";
}

function formatCell(cell: ResourceCell | undefined): string {
  if (cell == null) {
    return "";
  }

  return cell.isEstimated ? formatEstimatedAmount(cell.value) : formatCompactAmount(cell.value);
}

/** A column's header icon, or a stand-in lettered from its name where the resource has no image of its own. */
function ColumnIcon({ column }: { column: ResourceColumn }) {
  switch (column.icon.kind) {
    case "image":
      return <img src={column.icon.src} alt="" className="object-contain" style={{ width: HEADER_ICON_PX, height: HEADER_ICON_PX }} />;
    case "asset":
      return <AssetIconImage iconPath={column.icon.src} size={HEADER_ICON_PX} />;
    case "standIn":
      return (
        <span
          className="flex items-center justify-center rounded bg-slate-200 text-[10px] font-semibold text-slate-600"
          style={{ width: HEADER_ICON_PX, height: HEADER_ICON_PX }}
          data-testid="resource-icon-stand-in">
          {column.name.slice(0, 2)}
        </span>
      );
  }
}

/**
 * The Resource view's table: what each of the settlement's own tiles yields, a column per resource, and the settlement's total beneath.
 *
 * Highlights the row of the tile the mouse is over in the grid beside it.
 */
export default function TerritoryResourceTable({ table, highlightedTileKey }: TerritoryResourceTableProps) {
  return (
    <table className="text-sm text-slate-700" aria-label="Territory resources">
      <thead>
        <tr className="border-b border-slate-300">
          {table.columns.map((column) => (
            <th key={column.key} scope="col" className="px-2 py-1" aria-label={column.name}>
              <Tooltip content={column.name} className="justify-center">
                <ColumnIcon column={column} />
              </Tooltip>
            </th>
          ))}
        </tr>
      </thead>
      <tbody>
        {table.rows.map((row) => (
          <tr
            key={row.tileKey}
            className={`border-b border-slate-100 ${rowBackground(row, highlightedTileKey)}`}
            data-tile-key={row.tileKey}
            data-occupied={row.isOccupied ? "true" : undefined}
            aria-current={row.tileKey === highlightedTileKey ? "true" : undefined}
            aria-label={`Tile (${row.x}, ${row.y})`}>
            {table.columns.map((column) => (
              <td key={column.key} className="px-2 py-1 text-right tabular-nums">
                {formatCell(row.cells.get(column.key))}
              </td>
            ))}
          </tr>
        ))}
      </tbody>
      <tfoot>
        {/* No label column, so the total is told apart by its rule and weight, and named for screen readers. */}
        <tr className="border-t border-slate-300 font-semibold" aria-label="Total" data-testid="resource-total-row">
          {table.columns.map((column) => (
            <td key={column.key} className="px-2 py-1 text-right tabular-nums">
              {formatCell(table.totals.get(column.key))}
            </td>
          ))}
        </tr>
      </tfoot>
    </table>
  );
}
