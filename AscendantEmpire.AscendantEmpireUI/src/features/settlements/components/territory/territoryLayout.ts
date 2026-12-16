import { BORDER_STROKE_PX, type BorderStroke } from "@/components/map/BorderStrokeLayer";
import type { RiverStroke } from "@/components/map/RiverStrokeLayer";
import { canonicalRiverEdgeId } from "@/components/map/riverStrokes";
import type { TerritoryTile } from "@/features/settlements/api/settlementTerritoryApi";

type Side = "north" | "east" | "south" | "west";

/** Where the grid places a tile: its column and row, counted from the top-left of the smallest box that holds every tile. */
export interface TerritoryCell {
  column: number;
  row: number;
}

export interface TerritoryLayout {
  columns: number;
  rows: number;
  cellOf: (tile: Pick<TerritoryTile, "offsetX" | "offsetY">) => TerritoryCell;
}

/**
 * Lays the tiles out by their offset from the settlement, in the smallest box that holds them all.
 *
 * The box is not filled: territory is irregular, so a cell no tile lands in is simply left empty.
 */
export function layoutTerritory(tiles: readonly TerritoryTile[]): TerritoryLayout {
  if (tiles.length === 0) {
    return { columns: 0, rows: 0, cellOf: () => ({ column: 0, row: 0 }) };
  }

  const minOffsetX = Math.min(...tiles.map((tile) => tile.offsetX));
  const minOffsetY = Math.min(...tiles.map((tile) => tile.offsetY));
  const maxOffsetX = Math.max(...tiles.map((tile) => tile.offsetX));
  const maxOffsetY = Math.max(...tiles.map((tile) => tile.offsetY));

  return {
    columns: maxOffsetX - minOffsetX + 1,
    rows: maxOffsetY - minOffsetY + 1,
    cellOf: (tile) => ({ column: tile.offsetX - minOffsetX, row: tile.offsetY - minOffsetY }),
  };
}

const NEIGHBOUR_STEP: Record<Side, { dx: number; dy: number }> = {
  north: { dx: 0, dy: -1 },
  east: { dx: 1, dy: 0 },
  south: { dx: 0, dy: 1 },
  west: { dx: -1, dy: 0 },
};

/** The two ends of one side of a cell, in grid pixels. */
function sideLine(cell: TerritoryCell, side: Side, tileSizePx: number, inset = 0) {
  const left = cell.column * tileSizePx;
  const top = cell.row * tileSizePx;
  const right = left + tileSizePx;
  const bottom = top + tileSizePx;

  switch (side) {
    case "north":
      return { x1: left, y1: top + inset, x2: right, y2: top + inset };
    case "south":
      return { x1: left, y1: bottom - inset, x2: right, y2: bottom - inset };
    case "west":
      return { x1: left + inset, y1: top, x2: left + inset, y2: bottom };
    case "east":
      return { x1: right - inset, y1: top, x2: right - inset, y2: bottom };
  }
}

/**
 * The river edges to draw over the grid, each once.
 *
 * Both tiles either side of a river report it, so edges are keyed by where they fall on the grid rather than by which tile reported them. Keyed on the grid rather
 * than on world coordinates because a territory straddling a wrapping edge has neighbours whose world coordinates do not line up.
 */
export function territoryRiverStrokes(tiles: readonly TerritoryTile[], layout: TerritoryLayout, tileSizePx: number): RiverStroke[] {
  const strokes = new Map<string, RiverStroke>();

  for (const tile of tiles) {
    if (tile.rivers == null) {
      continue;
    }

    const cell = layout.cellOf(tile);

    for (const side of ["north", "east", "south", "west"] as const) {
      const width = tile.rivers[side];

      if (width === "None") {
        continue;
      }

      // North and West are the neighbour's South and East, so every edge has one name whichever side reported it.
      const key =
        side === "north"
          ? `${cell.column},${cell.row - 1},south`
          : side === "west"
            ? `${cell.column - 1},${cell.row},east`
            : `${cell.column},${cell.row},${side}`;

      if (!strokes.has(key)) {
        strokes.set(key, { key, edgeId: canonicalRiverEdgeId(tile.x, tile.y, side), width, ...sideLine(cell, side, tileSizePx) });
      }
    }
  }

  return [...strokes.values()];
}

/**
 * The settlement's boundary: every side of a territory tile whose neighbour is not territory, inset into the territory tile so the line sits on its own ground.
 */
export function territoryBoundaryStrokes(tiles: readonly TerritoryTile[], layout: TerritoryLayout, tileSizePx: number, colour: string): BorderStroke[] {
  const territoryKeys = new Set(tiles.filter((tile) => tile.isTerritory).map((tile) => `${tile.offsetX},${tile.offsetY}`));
  const strokes: BorderStroke[] = [];

  for (const tile of tiles) {
    if (!tile.isTerritory) {
      continue;
    }

    const cell = layout.cellOf(tile);

    for (const side of ["north", "east", "south", "west"] as const) {
      const { dx, dy } = NEIGHBOUR_STEP[side];

      if (territoryKeys.has(`${tile.offsetX + dx},${tile.offsetY + dy}`)) {
        continue;
      }

      strokes.push({
        key: `${tile.offsetX},${tile.offsetY},${side}`,
        colours: [colour],
        isDashed: false,
        ...sideLine(cell, side, tileSizePx, BORDER_STROKE_PX / 2),
      });
    }
  }

  return strokes;
}
