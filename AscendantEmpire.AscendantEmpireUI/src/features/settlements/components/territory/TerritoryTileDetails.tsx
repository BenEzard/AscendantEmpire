import { LuCircleDashed, LuPickaxe, LuX } from "react-icons/lu";

import { ToolbarExclusiveButtons, type ToolbarExclusiveItem } from "@/components/ui";
import type { TileSelection } from "@/features/settlements/api/settlementExpansionOrderApi";

/** The ring and the cross match the marks the grid draws on Auto and excluded tiles. */
const SELECTION_ITEMS: ToolbarExclusiveItem[] = [
  { type: "button", key: "Player", tooltip: "Work this tile", icon: <LuPickaxe size={20} aria-hidden /> },
  { type: "button", key: "Auto", tooltip: "Let the game choose", icon: <LuCircleDashed size={20} aria-hidden /> },
  { type: "button", key: "Excluded", tooltip: "Don't use", icon: <LuX size={20} aria-hidden /> },
];

export interface TerritoryTileDetailsProps {
  x: number;
  y: number;
  /** What is known of the tile, a line for each fact. */
  description: readonly string[];
  selection: TileSelection;
  onSelectionChange: (selection: TileSelection) => void;
  /** Set until the saved order is known, since a save made before then would replace it. */
  disabled: boolean;
}

/** The tile selected in the grid: what is known of it, and a bar showing and setting whether the settlement works it. */
export default function TerritoryTileDetails({ x, y, description, selection, onSelectionChange, disabled }: TerritoryTileDetailsProps) {
  return (
    <section className="mb-2 flex flex-col items-start gap-1 border-b border-slate-300 px-2 pb-2 text-sm text-slate-700" aria-label="Selected tile">
      <h3 className="font-semibold tabular-nums">
        Tile {x}, {y}
      </h3>
      {description.map((line) => (
        <p key={line}>{line}</p>
      ))}
      <ToolbarExclusiveButtons joined items={SELECTION_ITEMS} value={selection} onChange={(next) => onSelectionChange(next as TileSelection)} disabled={disabled} />
    </section>
  );
}
