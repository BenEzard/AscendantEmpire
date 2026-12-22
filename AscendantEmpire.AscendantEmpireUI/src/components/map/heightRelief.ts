/** The smallest difference in height between neighbouring tiles that is a cliff. */
export const CLIFF_DIFFERENCE = 3;

/** The tile size the measurements below were chosen at. Everything scales from it. */
const DESIGN_TILE_PX = 50;

const LIGHTENING_PER_LEVEL = 0.07;
const BAND_PX_PER_LEVEL = 5;
const MAX_BAND_PX = 20;
const TOOTH_LENGTH_PX = 13;
const TOOTH_SPACING_PX = 7;

export interface HeightBand {
  /** `"x,y,side"`, naming the lower tile and the side of it the band runs along. */
  key: string;
  /** Grid pixels, inside the lower tile. */
  x: number;
  y: number;
  width: number;
  height: number;
  shade: "dark" | "light";
}

export interface CliffMark {
  key: string;
  path: string;
}

type Side = "north" | "east" | "south" | "west";

/** White laid over a tile's biome colour, so higher ground reads as lighter. */
export function heightLightening(altitude: number): number {
  return Math.max(0, altitude) * LIGHTENING_PER_LEVEL;
}

/**
 * Works out the shading and cliff marks that make a grid of heights look raised.
 *
 * Light falls from the north-west. The lower tile of each pair carries the mark: a shadow where the higher ground is to its north or west, and a
 * lit edge where it is to the south or east.
 *
 * @param altitudes Indexed `[y][x]`, with null where the height is unknown. Nothing is drawn against such a tile, so its height is not given away.
 */
export function buildHeightRelief(altitudes: readonly (readonly (number | null)[])[], tileSizePx: number): { bands: HeightBand[]; cliffs: CliffMark[] } {
  const bands: HeightBand[] = [];
  const cliffs: CliffMark[] = [];

  const addEdge = (x: number, y: number, side: Side, difference: number) => {
    const key = `${x},${y},${side}`;

    bands.push(buildBand(key, x, y, side, difference, tileSizePx));

    if (difference >= CLIFF_DIFFERENCE) {
      cliffs.push({ key, path: buildCliffPath(x, y, side, tileSizePx) });
    }
  };

  altitudes.forEach((row, y) => {
    row.forEach((altitude, x) => {
      if (altitude == null) {
        return;
      }

      const east = row[x + 1];
      const south = altitudes[y + 1]?.[x];

      if (east != null && altitude > east) {
        addEdge(x + 1, y, "west", altitude - east);
      } else if (east != null && altitude < east) {
        addEdge(x, y, "east", east - altitude);
      }

      if (south != null && altitude > south) {
        addEdge(x, y + 1, "north", altitude - south);
      } else if (south != null && altitude < south) {
        addEdge(x, y, "south", south - altitude);
      }
    });
  });

  return { bands, cliffs };
}

function buildBand(key: string, tileX: number, tileY: number, side: Side, difference: number, tileSizePx: number): HeightBand {
  const thickness = (Math.min(MAX_BAND_PX, difference * BAND_PX_PER_LEVEL) * tileSizePx) / DESIGN_TILE_PX;
  const isUpright = side === "west" || side === "east";

  return {
    key,
    x: tileX * tileSizePx + (side === "east" ? tileSizePx - thickness : 0),
    y: tileY * tileSizePx + (side === "south" ? tileSizePx - thickness : 0),
    width: isUpright ? thickness : tileSizePx,
    height: isUpright ? tileSizePx : thickness,
    shade: side === "west" || side === "north" ? "dark" : "light",
  };
}

/** A line along the edge, with teeth pointing down into the lower tile. */
function buildCliffPath(tileX: number, tileY: number, side: Side, tileSizePx: number): string {
  const scale = tileSizePx / DESIGN_TILE_PX;
  const tooth = TOOTH_LENGTH_PX * scale;
  const spacing = TOOTH_SPACING_PX * scale;
  const left = tileX * tileSizePx;
  const top = tileY * tileSizePx;
  const isUpright = side === "west" || side === "east";
  const edgeX = side === "east" ? left + tileSizePx : left;
  const edgeY = side === "south" ? top + tileSizePx : top;
  const reach = side === "west" || side === "north" ? tooth : -tooth;

  const parts = [`M${edgeX} ${edgeY}${isUpright ? "v" : "h"}${tileSizePx}`];

  for (let along = spacing / 2; along < tileSizePx; along += spacing) {
    parts.push(isUpright ? `M${edgeX} ${edgeY + along}h${reach}` : `M${edgeX + along} ${edgeY}v${reach}`);
  }

  return parts.join("");
}
