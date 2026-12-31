import { http } from "@/api/http";

/**
 * How much of one asset a distribution holds on a tile, as this player is told it.
 *
 * Carries the asset's display values, resolved here from the lookup the response sends beside the entries, so nothing downstream has to resolve an id.
 */
export interface PlayerMapResourceAssetAmount {
  assetId: number;

  /** What the player calls the asset — "Oak". */
  displayName: string;

  /** The asset's catalogue image. Never null, unlike a MapResource type's: an empty path falls back to a generic glyph where it is drawn. */
  iconPath: string;

  /**
   * This player's estimate of the amount, in whole units, which may be a fraction of one.
   *
   * Never the true amount. Every asset of one distribution is moved by the same multiplier, so the shares read true even though the figures do not.
   */
  estimatedAmount: number;
}

/**
 * One MapResource the player has discovered, on the tile it sits on.
 *
 * Carries the type's display values, resolved here from the lookup the response sends beside the entries, so a tile is still drawn without fetching the
 * MapResource catalogue and nothing downstream has to resolve an id.
 */
export interface PlayerMapResource {
  x: number;
  y: number;

  /** Which of the tile's two places it takes: 1 or 2. Two resources on one tile are drawn in this order. */
  slot: number;

  mapResourceTypeId: number;
  code: string;
  displayName: string;

  /**
   * The image to draw on the tile, or null for a type the biome already says — a forest's wood. The game map draws no marker at all for those, and names
   * them in the tile's title instead.
   */
  iconPath: string | null;

  /** The technology that would let the player extract the type, or null when nothing is stopping them. */
  requiredTechnologyName: string | null;

  /**
   * Whether one of the player's observers can see the tile right now.
   *
   * When false this is what the player last saw on the tile, which may be out of date, and no quantity comes with it. An emptied patch is never sent for a
   * tile in sight.
   */
  isObserved: boolean;

  /**
   * What this player is shown in place of the true quantity, in whole units. An estimate, moved by their own fixed error — never the amount really on the
   * tile.
   *
   * Null where there is no number to give: the tile is not observed, or the resource holds its quantity in layers to survey or in `assetAmounts`.
   */
  estimatedQuantity: number | null;

  /**
   * What a distribution holds, per asset, largest first.
   *
   * Empty wherever there is nothing to report: any other kind of resource, a tile outside live sight, or a type authored with no fuzzy range.
   */
  assetAmounts: readonly PlayerMapResourceAssetAmount[];
}

/** The response as it arrives. Every field is optional on the wire, so a missing one is read as absent rather than trusted. */
type PlayerMapResourceWireDto = {
  x?: number;
  y?: number;
  slot?: number;
  mapResourceTypeId?: number;
  isObserved?: boolean;
  estimatedQuantity?: number | null;
  assetAmounts?: readonly { assetId?: number; estimatedAmount?: number }[] | null;
};

/** One kind of MapResource, described once for every entry naming it. */
type PlayerMapResourceTypeWireDto = {
  id?: number;
  code?: string;
  displayName?: string;
  iconPath?: string | null;
  requiredTechnologyName?: string | null;
};

/** One asset a distribution holds, described once for every amount naming it. */
type PlayerMapResourceAssetWireDto = {
  id?: number;
  displayName?: string;
  iconPath?: string;
};

type PlayerMapResourcesWireDto = {
  resources?: PlayerMapResourceWireDto[] | null;
  types?: readonly PlayerMapResourceTypeWireDto[] | null;
  assets?: readonly PlayerMapResourceAssetWireDto[] | null;
};

/**
 * Every MapResource the current player has discovered, across the whole map, ordered by tile and then slot.
 *
 * Read once for the map rather than per tile, so drawing a tile is a lookup. The game and player come from the game token, not the request.
 *
 * The response names each type and asset once and has the entries reference them by id; this is where that is folded back out, so every caller above sees
 * resources that already carry their own names and icons. Resolved rather than left as ids on purpose: the markers are grouped once per read and memoised on
 * that one array, so a second source of display values would be a second thing for the map to wait on.
 */
export async function getPlayerMapResources(): Promise<PlayerMapResource[]> {
  const { data } = await http.get<PlayerMapResourcesWireDto>("/campaign-map/player/map-resources");

  const typesById = new Map((data.types ?? []).filter((type) => typeof type?.id === "number").map((type) => [type.id!, type]));
  const assetsById = new Map((data.assets ?? []).filter((asset) => typeof asset?.id === "number").map((asset) => [asset.id!, asset]));

  return (data.resources ?? []).map((resource) => {
    // A type the lookup does not describe leaves the entry unnamed rather than dropping the tile, which is how an absent field has always been read here.
    const type = typesById.get(resource.mapResourceTypeId ?? 0);

    return {
      x: resource.x ?? 0,
      y: resource.y ?? 0,
      slot: resource.slot ?? 0,
      mapResourceTypeId: resource.mapResourceTypeId ?? 0,
      code: type?.code ?? "",
      displayName: type?.displayName ?? "",
      iconPath: type?.iconPath ?? null,
      requiredTechnologyName: type?.requiredTechnologyName ?? null,
      isObserved: resource.isObserved ?? false,
      estimatedQuantity: resource.estimatedQuantity ?? null,
      // An asset missing its id or its figure is dropped rather than defaulted, as a food source is in tileSustenanceApi: a wood listed as "0" would say it
      // has been stripped out of the tile, which is a different fact from the read having lost it.
      assetAmounts: (resource.assetAmounts ?? [])
        .filter((amount): amount is { assetId: number; estimatedAmount: number } =>
          typeof amount?.assetId === "number" && typeof amount.estimatedAmount === "number")
        .map((amount) => {
          const asset = assetsById.get(amount.assetId);

          return {
            assetId: amount.assetId,
            displayName: asset?.displayName ?? "",
            iconPath: asset?.iconPath ?? "",
            estimatedAmount: amount.estimatedAmount,
          };
        }),
    };
  });
}
