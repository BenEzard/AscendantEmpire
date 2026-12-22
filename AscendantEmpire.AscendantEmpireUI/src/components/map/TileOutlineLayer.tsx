import React from "react";

const LAYER_STYLE: React.CSSProperties = { position: "absolute", left: 0, top: 0, pointerEvents: "none" };

export interface TileOutlineLayerProps {
  /** The tiles to draw a line around, as `"x,y"`. */
  tileKeys: ReadonlySet<string>;
  columns: number;
  rows: number;
  tileSizePx: number;
}

/** Draws a yellow line around a group of tiles, leaving out the sides they share. */
const TileOutlineLayer = React.memo(function TileOutlineLayer({ tileKeys, columns, rows, tileSizePx }: TileOutlineLayerProps) {
  const path = React.useMemo(
    () =>
      [...tileKeys]
        .flatMap((key) => {
          const [x, y] = key.split(",").map(Number);
          const left = x * tileSizePx;
          const top = y * tileSizePx;

          return [
            tileKeys.has(`${x},${y - 1}`) ? "" : `M${left} ${top}h${tileSizePx}`,
            tileKeys.has(`${x},${y + 1}`) ? "" : `M${left} ${top + tileSizePx}h${tileSizePx}`,
            tileKeys.has(`${x - 1},${y}`) ? "" : `M${left} ${top}v${tileSizePx}`,
            tileKeys.has(`${x + 1},${y}`) ? "" : `M${left + tileSizePx} ${top}v${tileSizePx}`,
          ];
        })
        .join(""),
    [tileKeys, tileSizePx],
  );

  return (
    <svg style={LAYER_STYLE} width={columns * tileSizePx} height={rows * tileSizePx} aria-hidden="true" data-testid="tile-outline">
      <path d={path} fill="none" stroke="#facc15" strokeWidth={4} strokeLinecap="square" />
    </svg>
  );
});

export default TileOutlineLayer;
