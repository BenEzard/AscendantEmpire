import React from "react";

const LAYER_STYLE: React.CSSProperties = {
  position: "absolute",
  left: 0,
  top: 0,
  pointerEvents: "none",
};

/** The side of one pattern cell. Small enough to repeat a few times across a tile. */
const PATTERN_SIZE = 12;

const INK = "rgba(0,0,0,0.35)";
const LINE = {
  fill: "none",
  stroke: INK,
  strokeWidth: 1,
  strokeLinecap: "round",
} as const;

/** What each catalogue icon name draws in one pattern cell. A name missing here draws as a plain fill. */
const TEXTURES: Record<string, React.ReactNode> = {
  Sand: (
    <g fill={INK}>
      <circle cx={2} cy={3} r={0.8} />
      <circle cx={8} cy={6} r={0.8} />
      <circle cx={4} cy={10} r={0.8} />
    </g>
  ),
  Rock: <path {...LINE} d="M2 4 L5 2 L7 5 L4 7 Z M8 9 L10 8 L11 10 L9 11 Z" />,
  Reeds: <path {...LINE} d="M3 11 V4 M5 11 V6 M9 11 V5" />,
  Ripple: <path {...LINE} d="M1 5 Q3 3 5 5 M7 10 Q9 8 11 10" />,
  Reef: (
    <g {...LINE}>
      <circle cx={3} cy={3} r={1.5} />
      <circle cx={9} cy={8} r={1.5} />
    </g>
  ),
  Roots: <path {...LINE} d="M1 11 Q3 6 6 11 M6 11 Q9 6 11 11" />,
  Dunes: <path {...LINE} d="M0 8 Q6 2 12 8" />,
  Salt: <path {...LINE} d="M0 6 H4 L6 2 M4 6 L6 10 H12" />,
  Channel: <path {...LINE} strokeDasharray="2 2" d="M0 3 H12 M0 9 H12" />,
  Oasis: <circle cx={6} cy={6} r={1.6} fill="rgba(20,90,160,0.45)" />,
  Hatch: <path {...LINE} d="M0 12 L12 0 M-3 3 L3 -3 M9 15 L15 9" />,
  Snow: <path {...LINE} stroke="rgba(80,110,140,0.5)" d="M3 2 V5 M1.5 3.5 H4.5 M9 7 V10 M7.5 8.5 H10.5" />,
  Crevasse: <path {...LINE} d="M0 6 L3 3 L6 8 L9 4 L12 6" />,
  Mud: <path {...LINE} d="M1 3 H5 M7 7 H11 M2 10 H5" />,
  Grass: <path {...LINE} d="M2 8 L3 5 L4 8 M7 11 L8 8 L9 11" />,
  Water: <path {...LINE} d="M0 3 Q3 1 6 3 T12 3 M0 9 Q3 7 6 9 T12 9" />,
  Ford: (
    <g fill="rgba(90,80,60,0.45)">
      <circle cx={3} cy={6} r={1.6} />
      <circle cx={9} cy={6} r={1.6} />
    </g>
  ),
  Stream: <path {...LINE} stroke="rgba(20,90,160,0.55)" d="M0 6 Q3 3 6 6 T12 6" />,
};

/** Whether the icon name has a texture to draw. */
export function hasBiomeTexture(icon: string | null | undefined): icon is string {
  return icon != null && icon in TEXTURES;
}

/** The fill that paints the icon's shared pattern. */
export function biomeTextureFill(idPrefix: string, icon: string): string {
  return `url(#${idPrefix}-${icon})`;
}

export interface TexturedTile {
  x: number;
  y: number;
  icon: string;
}

export interface BiomeTextureLayerProps {
  /** Only the tiles with a texture. */
  tiles: readonly TexturedTile[];
  columns: number;
  rows: number;
  tileSizePx: number;
  /** Prefixes the pattern ids, which are document-wide, so other drawings (such as the legend) can use them. */
  idPrefix: string;
}

interface TextureRun {
  x: number;
  y: number;
  length: number;
  icon: string;
}

function textureRuns(tiles: readonly TexturedTile[], columns: number, rows: number): TextureRun[] {
  const grid = Array.from({ length: rows }, () => new Array<string | null>(columns).fill(null));

  for (const tile of tiles) {
    grid[tile.y][tile.x] = tile.icon;
  }

  const runs: TextureRun[] = [];

  for (let y = 0; y < rows; y++) {
    let x = 0;

    while (x < columns) {
      const icon = grid[y][x];
      let end = x + 1;

      while (end < columns && grid[y][end] === icon) {
        end++;
      }

      if (icon != null) {
        runs.push({ x, y, length: end - x, icon });
      }

      x = end;
    }
  }

  return runs;
}

/**
 * Draws each tile's biome texture over its fill, so ground can be told apart by more than colour.
 *
 * One pattern per icon is shared by every tile wearing it, and a row of like tiles is drawn as one rectangle, which keeps a full-size map cheap.
 */
const BiomeTextureLayer = React.memo(function BiomeTextureLayer({ tiles, columns, rows, tileSizePx, idPrefix }: BiomeTextureLayerProps) {
  const runs = React.useMemo(() => textureRuns(tiles, columns, rows), [tiles, columns, rows]);
  const icons = React.useMemo(() => [...new Set(tiles.map((tile) => tile.icon))], [tiles]);

  return (
    <svg style={LAYER_STYLE} width={columns * tileSizePx} height={rows * tileSizePx} aria-hidden="true" data-testid="biome-texture-layer">
      <defs>
        {icons.map((icon) => (
          <pattern key={icon} id={`${idPrefix}-${icon}`} width={PATTERN_SIZE} height={PATTERN_SIZE} patternUnits="userSpaceOnUse">
            {TEXTURES[icon]}
          </pattern>
        ))}
      </defs>
      {runs.map((run) => (
        <rect
          key={`${run.x},${run.y}`}
          x={run.x * tileSizePx}
          y={run.y * tileSizePx}
          width={run.length * tileSizePx}
          height={tileSizePx}
          fill={biomeTextureFill(idPrefix, run.icon)}
          data-texture={run.icon}
        />
      ))}
    </svg>
  );
});

export default BiomeTextureLayer;
