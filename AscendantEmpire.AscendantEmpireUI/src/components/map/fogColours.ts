/** Ground the player has never been to. Near-opaque, since what lies under it is unknown. */
export const UNEXPLORED_FOG_COLOUR = "rgba(48, 48, 48, 0.9)";

/** Tile edges over unexplored ground. Light, because the tiles' own dark borders cannot be seen through the fog. */
export const UNEXPLORED_GRIDLINE_COLOUR = "rgba(255, 255, 255, 0.12)";

/** Ground the player has explored but has nothing watching. Weak enough to read the terrain through. */
export const UNWATCHED_HAZE_COLOUR = "rgba(90, 90, 90, 0.35)";
