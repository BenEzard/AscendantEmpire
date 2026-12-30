import type { TileResource } from "@/features/entitysetuptool/api/technologyApi";

/** How each tile yield is named on screen, since an enum member name is not always a phrase. */
export const TILE_RESOURCE_LABELS: Record<TileResource, string> = {
  Forage: "Forage",
  Hunt: "Hunt",
  Fish: "Fish",
  RiverFish: "River Fish",
  Fodder: "Fodder",
  Wood: "Wood",
  Stone: "Stone",
  Bone: "Bone",
};
