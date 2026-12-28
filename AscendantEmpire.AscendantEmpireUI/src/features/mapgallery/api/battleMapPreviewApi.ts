import { http } from "@/api/http";
import type { BattleMapBiomeType } from "@/types/map/BattleMapBiome";
import type { BiomeType } from "@/types/map/Biome";

export interface BattleMapPreviewTile {
  x: number;
  y: number;
  altitudeLevel: number;
  biomeTypeId: BiomeType;
  battleMapBiomeTypeId: BattleMapBiomeType;
}

export interface BattleMapPreview {
  size: number;
  seed: string;
  tiles: BattleMapPreviewTile[];
}

export interface BattleMapPreviewParams {
  mapId: number;
  x: number;
  y: number;
  seed: string;
  size: number;
}

/** Generates the Battle Map a campaign tile would have. Nothing is saved. */
export async function getBattleMapPreview({ mapId, x, y, seed, size }: BattleMapPreviewParams, signal?: AbortSignal): Promise<BattleMapPreview> {
  const { data } = await http.get<BattleMapPreview>(`/map-gallery/${mapId}/tiles/${x}/${y}/battle-map-preview`, { params: { seed, size }, signal });

  return data;
}

export interface BattleMapPreviewVision {
  seenTiles: { x: number; y: number }[];
}

export interface BattleMapPreviewVisionParams extends BattleMapPreviewParams {
  /** The battle tile to look from. */
  battleX: number;
  battleY: number;
  sight: number;
}

/** What a Unit of the given Sight would see from a tile of a previewed Battle Map. Trees are ignored, as the preview has none. */
export async function getBattleMapPreviewVision(params: BattleMapPreviewVisionParams, signal?: AbortSignal): Promise<BattleMapPreviewVision> {
  const { mapId, x, y, ...query } = params;
  const { data } = await http.get<BattleMapPreviewVision>(`/map-gallery/${mapId}/tiles/${x}/${y}/battle-map-preview/vision`, { params: query, signal });

  return data;
}
