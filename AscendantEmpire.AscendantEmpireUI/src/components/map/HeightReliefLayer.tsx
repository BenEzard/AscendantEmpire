import React from "react";

import { buildHeightRelief, heightLightening } from "./heightRelief";

const LAYER_STYLE: React.CSSProperties = { position: "absolute", left: 0, top: 0, pointerEvents: "none" };

const CLIFF_COLOUR = "#2c2c2c";

export interface HeightReliefLayerProps {
  /** The height of every tile, indexed `[y][x]`. */
  altitudes: readonly (readonly number[])[];
  tileSizePx: number;
  /** Writes each tile's height on it. */
  showNumbers?: boolean;
}

/**
 * Draws the heights of a tile grid over it: higher ground is lighter, steps cast a shadow, and cliffs are marked with teeth pointing downhill.
 *
 * Knows nothing about where the heights came from, so any map with heights can use it. It never takes a pointer event from the tiles underneath.
 */
const HeightReliefLayer = React.memo(function HeightReliefLayer({ altitudes, tileSizePx, showNumbers = false }: HeightReliefLayerProps) {
  const { bands, cliffs } = React.useMemo(() => buildHeightRelief(altitudes, tileSizePx), [altitudes, tileSizePx]);

  const tiles = altitudes.flatMap((row, y) => row.map((altitude, x) => ({ key: `${x},${y}`, x, y, altitude })));

  return (
    <svg
      style={LAYER_STYLE}
      width={(altitudes[0]?.length ?? 0) * tileSizePx}
      height={altitudes.length * tileSizePx}
      aria-hidden="true"
      data-testid="height-relief">
      <g fill="#fff">
        {tiles
          .filter((tile) => tile.altitude > 0)
          .map((tile) => (
            <rect
              key={tile.key}
              x={tile.x * tileSizePx}
              y={tile.y * tileSizePx}
              width={tileSizePx}
              height={tileSizePx}
              opacity={heightLightening(tile.altitude)}
            />
          ))}
      </g>

      {bands.map((band) => (
        <rect
          key={band.key}
          x={band.x}
          y={band.y}
          width={band.width}
          height={band.height}
          fill={band.shade === "dark" ? "#000" : "#fff"}
          opacity={band.shade === "dark" ? 0.38 : 0.5}
          data-height-band={band.key}
        />
      ))}

      <g stroke={CLIFF_COLOUR} strokeWidth={tileSizePx / 25} fill="none">
        {cliffs.map((cliff) => (
          <path key={cliff.key} d={cliff.path} data-cliff={cliff.key} />
        ))}
      </g>

      {showNumbers && (
        <g
          fill="#1f2937"
          stroke="#fff"
          strokeWidth={3}
          paintOrder="stroke"
          fontSize={tileSizePx * 0.32}
          fontWeight={600}
          textAnchor="middle"
          dominantBaseline="central">
          {tiles.map((tile) => (
            <text key={tile.key} x={(tile.x + 0.5) * tileSizePx} y={(tile.y + 0.5) * tileSizePx}>
              {tile.altitude}
            </text>
          ))}
        </g>
      )}
    </svg>
  );
});

export default HeightReliefLayer;
