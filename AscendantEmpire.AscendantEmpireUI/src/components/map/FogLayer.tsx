import React from "react";

import { UNEXPLORED_FOG_COLOUR, UNEXPLORED_GRIDLINE_COLOUR, UNWATCHED_HAZE_COLOUR } from "./fogColours";

const LAYER_STYLE: React.CSSProperties = { position: "absolute", left: 0, top: 0, pointerEvents: "none" };

export interface FoggedTile {
  x: number;
  y: number;
  state: "unexplored" | "unwatched";
}

export interface FogLayerProps {
  /** Only the tiles under fog. A tile in clear sight is left out. */
  tiles: readonly FoggedTile[];
  columns: number;
  rows: number;
  tileSizePx: number;
}

/** Draws fog of war over a tile grid, with gridlines over the unexplored tiles. It never takes a pointer event from the tiles underneath. */
const FogLayer = React.memo(function FogLayer({ tiles, columns, rows, tileSizePx }: FogLayerProps) {
  const gridlineSizePx = tileSizePx - 1;
  const unexploredGridlines = tiles
    .filter((tile) => tile.state === "unexplored")
    .map((tile) => `M${tile.x * tileSizePx + 0.5} ${tile.y * tileSizePx + 0.5}h${gridlineSizePx}v${gridlineSizePx}h${-gridlineSizePx}z`)
    .join("");

  return (
    <svg style={LAYER_STYLE} width={columns * tileSizePx} height={rows * tileSizePx} aria-hidden="true" data-testid="fog-layer">
      {tiles.map((tile) => (
        <rect
          key={`${tile.x},${tile.y}`}
          x={tile.x * tileSizePx}
          y={tile.y * tileSizePx}
          width={tileSizePx}
          height={tileSizePx}
          fill={tile.state === "unexplored" ? UNEXPLORED_FOG_COLOUR : UNWATCHED_HAZE_COLOUR}
          data-fog={tile.state}
        />
      ))}
      {unexploredGridlines && <path d={unexploredGridlines} fill="none" stroke={UNEXPLORED_GRIDLINE_COLOUR} data-testid="unexplored-gridlines" />}
    </svg>
  );
});

export default FogLayer;
