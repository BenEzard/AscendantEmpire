import type { RiverWidth } from "@/types/map/Rivers";

/** A width a river can actually be drawn at. `"None"` never reaches here: an edge with no river produces no stroke at all. */
export type DrawableRiverWidth = Exclude<RiverWidth, "None">;

/**
 * How thick each width is drawn, in pixels. Large is twice Medium, so which of the two a river is reads at a glance and without
 * having to compare it against a neighbouring one.
 */
export const RIVER_STROKE_PX: Record<DrawableRiverWidth, number> = {
  Medium: 3,
  Large: 6,
};

/** How far the bow at the middle of an edge may swing off the tile boundary, as fractions of the edge's length. */
const _MIN_BOW = 0.06;
const _MAX_BOW = 0.14;

/** Where along the edge the bow peaks, as fractions of its length, so neighbouring bows don't all peak in lockstep. */
const _MIN_PEAK = 0.4;
const _MAX_PEAK = 0.6;

/** How far the control points reach along the edge, as a fraction of its length. */
const _HANDLE = 0.22;

/**
 * The one name an edge has whichever tile reports it: the `"x,y,south"` or `"x,y,east"` of the tile that owns it, as the server
 * stores it.
 *
 * @remarks The in-game map draws an edge from its North or West side when the owning neighbour is unexplored. Hashing that name
 * instead would reshape the river the moment the neighbour is explored.
 */
export function canonicalRiverEdgeId(x: number, y: number, side: "north" | "east" | "south" | "west"): string {
  switch (side) {
    case "north":
      return `${x},${y - 1},south`;
    case "west":
      return `${x - 1},${y},east`;
    default:
      return `${x},${y},${side}`;
  }
}

/** FNV-1a: cheap, stable across runs and machines, and enough spread for picking a curve. */
function hashEdgeId(edgeId: string): number {
  let hash = 0x811c9dc5;

  for (let index = 0; index < edgeId.length; index++) {
    hash ^= edgeId.charCodeAt(index);
    hash = Math.imul(hash, 0x01000193);
  }

  return hash >>> 0;
}

/** Eight bits of the hash, from `shift` up, as a fraction between 0 and 1. */
function hashFraction(hash: number, shift: number): number {
  return ((hash >>> shift) & 0xff) / 0xff;
}

/**
 * The SVG path for one river edge: a single bow off the straight boundary, shaped by the edge's id so it is the same on every load.
 *
 * @remarks The path starts and ends exactly on the tile corners, and leaves and arrives running along the boundary, so a straight
 * run of river edges joins without a kink. Callers must pass the endpoints in the order the owning tile would (left to right,
 * top to bottom), or the bow swings to the other side.
 */
export function riverEdgePath(edgeId: string, x1: number, y1: number, x2: number, y2: number): string {
  const hash = hashEdgeId(edgeId);
  const length = Math.hypot(x2 - x1, y2 - y1);

  if (length === 0) {
    return `M ${x1} ${y1} L ${x2} ${y2}`;
  }

  const alongX = (x2 - x1) / length;
  const alongY = (y2 - y1) / length;
  const direction = (hash & 1) === 0 ? 1 : -1;
  const bow = direction * length * (_MIN_BOW + hashFraction(hash, 1) * (_MAX_BOW - _MIN_BOW));
  const peak = length * (_MIN_PEAK + hashFraction(hash, 9) * (_MAX_PEAK - _MIN_PEAK));
  const handle = length * _HANDLE;

  const midX = x1 + alongX * peak - alongY * bow;
  const midY = y1 + alongY * peak + alongX * bow;

  const firstHandleX = x1 + alongX * handle;
  const firstHandleY = y1 + alongY * handle;
  const midHandleX = midX - alongX * handle;
  const midHandleY = midY - alongY * handle;
  const lastHandleX = x2 - alongX * handle;
  const lastHandleY = y2 - alongY * handle;

  return `M ${x1} ${y1} C ${round(firstHandleX)} ${round(firstHandleY)} ${round(midHandleX)} ${round(midHandleY)} ${round(midX)} ${round(midY)} S ${round(lastHandleX)} ${round(lastHandleY)} ${x2} ${y2}`;
}

function round(value: number): number {
  return Math.round(value * 100) / 100;
}
