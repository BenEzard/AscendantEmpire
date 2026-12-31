import React from "react";

const LAYER_STYLE: React.CSSProperties = { position: "absolute", left: 0, top: 0, pointerEvents: "none" };

export interface HeightNumbersLayerProps {
  /** The height of every tile, indexed `[y][x]`, or null where it is unknown. */
  altitudes: readonly (readonly (number | null)[])[];
  tileSizePx: number;
}

/** Writes each tile's height on it. Apart from the relief, so that trees can be drawn between the two. */
const HeightNumbersLayer = React.memo(function HeightNumbersLayer({ altitudes, tileSizePx }: HeightNumbersLayerProps) {
  return (
    <svg
      style={LAYER_STYLE}
      width={(altitudes[0]?.length ?? 0) * tileSizePx}
      height={altitudes.length * tileSizePx}
      aria-hidden="true"
      data-testid="height-numbers">
      <g
        fill="#1f2937"
        stroke="#fff"
        strokeWidth={2}
        paintOrder="stroke"
        opacity={0.6}
        fontSize={tileSizePx * 0.24}
        fontWeight={400}
        textAnchor="middle"
        dominantBaseline="central">
        {altitudes.flatMap((row, y) =>
          row.map((altitude, x) =>
            altitude == null ? null : (
              <text key={`${x},${y}`} x={(x + 0.5) * tileSizePx} y={(y + 0.5) * tileSizePx}>
                {altitude}
              </text>
            ),
          ),
        )}
      </g>
    </svg>
  );
});

export default HeightNumbersLayer;
