import type { PlayerMapResource } from "@/features/map/api/playerMapResourceApi";
import type { TileMapResourceAssetAmount, TileMapResourceMarker } from "@/features/map/components/TileTypes";
import { formatCompactAmount, formatEstimatedAmount } from "@/util/number";

/**
 * Groups the player's discovered MapResources by the tile they sit on, in slot order.
 *
 * Built once per read so the grid can look a tile up rather than scan the list, and so each tile is handed the same array identity on every render it does
 * not change in — a fresh array per tile would defeat the memo that keeps the map from re-rendering wholesale.
 *
 * Nothing is filtered out here, including a resource whose type has no icon: the tile decides what to draw, and a no-icon resource still belongs in the
 * tile's hover title.
 *
 * @returns A map keyed `"x,y"`, as the rest of the grid keys tiles.
 */
export function groupMapResourcesByTile(resources: readonly PlayerMapResource[]): ReadonlyMap<string, TileMapResourceMarker[]> {
  const byTile = new Map<string, TileMapResourceMarker[]>();

  for (const resource of resources) {
    const key = `${resource.x},${resource.y}`;

    const marker: TileMapResourceMarker = {
      slot: resource.slot,
      name: resource.displayName,
      iconPath: resource.iconPath,
      requiredTechnologyName: resource.requiredTechnologyName,
      estimatedQuantity: resource.estimatedQuantity,
      // The wire says displayName and the marker says name, matching the type's own field above.
      assetAmounts: resource.assetAmounts.map((amount) => ({
        assetId: amount.assetId,
        name: amount.displayName,
        iconPath: amount.iconPath,
        estimatedAmount: amount.estimatedAmount,
      })),
    };

    const onTile = byTile.get(key);

    if (onTile) {
      onTile.push(marker);
    } else {
      byTile.set(key, [marker]);
    }
  }

  // The server already orders by tile and slot; sorted again here so a tile's drawing order is this module's promise rather than the read's.
  for (const onTile of byTile.values()) {
    onTile.sort((first, second) => first.slot - second.slot);
  }

  return byTile;
}

/**
 * Names a tile's MapResources the way the hover title and the toolbar's tooltips both say it: "Berries (~1.2k), Copper".
 *
 * A resource with no estimate is named alone rather than with a 0 or a dash. There is a real difference between a patch the player cannot see the size of
 * and one that has been stripped bare, and only the second is a number.
 */
export function describeMapResources(markers: readonly TileMapResourceMarker[]): string {
  return markers.map((marker) => describeMapResource(marker)).join(", ");
}

/**
 * A distribution's assets, less the ones too small to be worth drawing.
 *
 * A sub-unit asset is not actionable in either direction: extraction takes from each asset in proportion and floors each take to a whole number, so a trace
 * yields nothing until one extraction is large enough for its share to reach 1 — for a unit in a ten-thousand-unit forest, felling the tile. And growth is
 * shared in proportion to current amounts, so its share never improves. Drawing it would spend a slot in a cramped bar on a wood the player can never use,
 * and `~0` discloses "negligible" just as plainly as a true figure would.
 *
 * The rule is expressed against the formatter rather than a threshold of its own, so the boundary stays wherever the formatter's floor is. The cost: a forest
 * holding a trace of ebony cannot be told from one holding none.
 */
export function drawableAssetAmounts(marker: TileMapResourceMarker): readonly TileMapResourceAssetAmount[] {
  return marker.assetAmounts.filter((amount) => formatCompactAmount(amount.estimatedAmount) !== "0");
}

/**
 * One resource named with its estimate, for a tooltip of its own.
 *
 * A distribution names its assets instead of itself — "Timber: Oak (~200), Generic (~10k)" — since which woods are in a forest is the useful fact about it.
 * Off live sight it carries no amounts, so it falls back to its own name, as does one whose every asset is a trace.
 *
 * Tilded, because a quantity the player is shown for a patch is always their own fuzzed estimate of it and never the true amount.
 *
 * One the player cannot use yet says what it is waiting for: "Deer (~40) – needs Tracking".
 */
export function describeMapResource(marker: TileMapResourceMarker): string {
  const need = marker.requiredTechnologyName == null ? "" : ` – needs ${marker.requiredTechnologyName}`;
  const drawable = drawableAssetAmounts(marker);

  if (drawable.length > 0) {
    return `${marker.name}: ${drawable.map((amount) => `${amount.name} (${formatEstimatedAmount(amount.estimatedAmount)})`).join(", ")}${need}`;
  }

  return marker.estimatedQuantity == null ? `${marker.name}${need}` : `${marker.name} (${formatEstimatedAmount(marker.estimatedQuantity)})${need}`;
}
