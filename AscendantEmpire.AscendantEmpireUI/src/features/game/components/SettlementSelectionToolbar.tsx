import Tooltip from "@/components/ui/Tooltip";
import ObservedStructure from "@/features/map/components/ObservedStructure";
import { TILE_SIZE_PX } from "@/features/map/components/TileGrid";
import type { ObservedStructureTile } from "@/features/map/components/TileTypes";

export interface SettlementSelectionToolbarProps {
  /** The settlement standing on the selected tile, or null when there is none in sight (renders nothing). */
  settlement: ObservedStructureTile | null;

  /** Whether the settlement is the player's to manage. Anyone else's, or one still being built, is shown without an action. */
  canOpen: boolean;

  onOpen: (settlement: ObservedStructureTile) => void;
}

/**
 * The settlement on the selected tile, docked between the tile bar and the force selection bar.
 *
 * <remarks>
 * The art is drawn at map size inside a tile-sized box, as the force bar draws its units, with the name cut short beneath it. A settlement still going up
 * keeps the map's completion bar and says how far along it is. Only one the player can manage is a button; the rest are the same entry with nothing to press.
 * </remarks>
 */
export default function SettlementSelectionToolbar({ settlement, canOpen, onOpen }: SettlementSelectionToolbarProps) {
  if (settlement?.settlementName == null) {
    return null;
  }

  const name = settlement.settlementName;
  const isBuilding = settlement.completionPercent < 100;
  // Rounded down, so a site never reads as finished before it is.
  const buildingPercent = Math.floor(Math.max(0, settlement.completionPercent));
  const label = isBuilding ? `${name}, building ${buildingPercent}%` : name;

  const content = (
    <>
      <span className="settlement-selection-toolbar__marker" style={{ width: TILE_SIZE_PX, height: TILE_SIZE_PX }}>
        <ObservedStructure structure={settlement} />
      </span>
      <span className="settlement-selection-toolbar__name">{name}</span>
      {isBuilding && (
        <span className="settlement-selection-toolbar__status" aria-hidden="true">
          Building {buildingPercent}%
        </span>
      )}
    </>
  );

  return (
    <div className="settlement-selection-toolbar" aria-label="Settlement selection toolbar">
      {/* The full name on hover, since a long one is cut short under the art. */}
      <Tooltip content={name}>
        {canOpen ? (
          <button type="button" className="settlement-selection-toolbar__entry settlement-selection-toolbar__entry--openable" aria-label={`Open ${label}`} onClick={() => onOpen(settlement)}>
            {content}
          </button>
        ) : (
          <div className="settlement-selection-toolbar__entry" role="img" aria-label={label}>
            {content}
          </div>
        )}
      </Tooltip>
    </div>
  );
}
