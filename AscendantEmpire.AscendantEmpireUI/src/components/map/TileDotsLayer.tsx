import React from "react";

const LAYER_STYLE: React.CSSProperties = { position: "absolute", left: 0, top: 0, pointerEvents: "none" };

export interface TileDotsLayerProps {
  /** The tiles to draw a dot in, as `"x,y"`. */
  tileKeys: ReadonlySet<string>;
  columns: number;
  rows: number;
  tileSizePx: number;
}

/** Draws a yellow dot in each of a group of tiles, near the bottom so that it stays clear of the height number. */
const TileDotsLayer = React.memo(function TileDotsLayer({ tileKeys, columns, rows, tileSizePx }: TileDotsLayerProps) {
  // A line of no length with round ends draws as a dot, so one path holds them all.
  const path = React.useMemo(
    () =>
      [...tileKeys]
        .map((key) => {
          const [x, y] = key.split(",").map(Number);

          return `M${(x + 0.5) * tileSizePx} ${(y + 0.82) * tileSizePx}h0`;
        })
        .join(""),
    [tileKeys, tileSizePx],
  );

  return (
    <svg style={LAYER_STYLE} width={columns * tileSizePx} height={rows * tileSizePx} aria-hidden="true" data-testid="tile-dots">
      <path d={path} fill="none" stroke="#1f2937" strokeWidth={tileSizePx * 0.2} strokeLinecap="round" />
      <path d={path} fill="none" stroke="#facc15" strokeWidth={tileSizePx * 0.16} strokeLinecap="round" />
    </svg>
  );
});

export default TileDotsLayer;
