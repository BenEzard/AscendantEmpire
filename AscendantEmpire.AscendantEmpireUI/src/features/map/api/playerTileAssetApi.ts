import { http } from "@/api/http";

/**
 * One pile of a dropped asset on a tile, as this player knows it.
 *
 * Carries the asset's display values, resolved here from the lookup the response sends beside the piles.
 */
export interface PlayerTileAsset {
  x: number;
  y: number;
  assetId: number;
  displayName: string;
  iconPath: string;
  /** Whole units. Live while the tile is observed, otherwise what the player last saw. */
  quantity: number;
  isObserved: boolean;
}

/** The response as it arrives. Every field is optional on the wire, so a missing one is read as absent rather than trusted. */
type PlayerTileAssetsWireDto = {
  piles?: readonly { x?: number; y?: number; assetId?: number; quantity?: number; isObserved?: boolean }[] | null;
  assets?: readonly { id?: number; displayName?: string; iconPath?: string }[] | null;
};

/**
 * Every pile of dropped assets the current player knows of, across the whole map, ordered by tile and then asset.
 *
 * The game and player come from the game token. Reading it is also what makes the server remember the piles in sight.
 */
export async function getPlayerTileAssets(): Promise<PlayerTileAsset[]> {
  const { data } = await http.get<PlayerTileAssetsWireDto>("/campaign-map/player/tile-assets");

  const assetsById = new Map((data.assets ?? []).filter((asset) => typeof asset?.id === "number").map((asset) => [asset.id!, asset]));

  return (data.piles ?? []).map((pile) => {
    const asset = assetsById.get(pile.assetId ?? 0);

    return {
      x: pile.x ?? 0,
      y: pile.y ?? 0,
      assetId: pile.assetId ?? 0,
      displayName: asset?.displayName ?? "",
      iconPath: asset?.iconPath ?? "",
      quantity: pile.quantity ?? 0,
      isObserved: pile.isObserved ?? false,
    };
  });
}
