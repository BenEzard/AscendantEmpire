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
