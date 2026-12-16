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
