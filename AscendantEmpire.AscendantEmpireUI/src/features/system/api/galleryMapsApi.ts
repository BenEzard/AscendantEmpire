// API service for the dev System tool's Gallery Maps page. The listing reuses the map gallery's search; the delete
// requires the DeleteGame permission, and the bearer token is attached by the http interceptor.

import { http } from "@/api/http";

export { searchMapGalleryIndexes as getGalleryMaps } from "@/features/mapgallery/api/mapGalleryApi";

/**
 * DELETE /map-gallery/{id} — starts a background purge of the gallery map and returns its processId (bare int, HTTP 201),
 * so the caller can poll GET /system/status for progress.
 *
 * The map is not gone when this resolves; it is gone when that poll reports the job complete.
 */
export async function deleteGalleryMap(campaignMapGalleryIndexId: number, signal?: AbortSignal): Promise<number> {
  const { data } = await http.delete<number>(`/map-gallery/${campaignMapGalleryIndexId}`, { signal });
  return data;
}
