import type { ExpansionStatus } from "@/features/settlements/api/settlementExpansionOrderApi";
import type { TerritoryTile } from "@/features/settlements/api/settlementTerritoryApi";

import { tileKeyOf } from "./resourceTableModel";

/** One numbered tile of the Expansion order, by its tile's world coordinates. */
export interface ExpansionPick {
  tileKey: string;
  x: number;
  y: number;
  number: number;
  /** Another player's force stands on the tile, as the Resources table judges it. */
  isOccupied: boolean;
  status: ExpansionStatus;
}

/** The settlement's own tile, which always holds 1. Offsets are taken from it, so it is the one at 0,0. */
export function isSettlementTile(tile: Pick<TerritoryTile, "offsetX" | "offsetY">): boolean {
  return tile.offsetX === 0 && tile.offsetY === 0;
}

/** Whether a click on the tile changes the order: the settlement's other territory tiles, but neither the ring around them nor the settlement's own tile. */
export function isPickableTile(tile: Pick<TerritoryTile, "isTerritory" | "offsetX" | "offsetY">): boolean {
  return tile.isTerritory && !isSettlementTile(tile);
}

/**
 * The picks after a click on a tile: added at the end if it was not picked, otherwise cut back to before it, taking it and every pick after it out.
 *
 * <remarks>
 * Each pick follows on from the ones before it, so undoing one undoes what came after; the next click then takes the clicked tile's number again. A tile that
 * is not pickable leaves the picks as they are.
 * </remarks>
 */
export function togglePick(picks: readonly string[], tile: TerritoryTile): readonly string[] {
  if (!isPickableTile(tile)) {
    return picks;
  }

  const tileKey = tileKeyOf(tile);
  const index = picks.indexOf(tileKey);

  return index === -1 ? [...picks, tileKey] : picks.slice(0, index);
}

/**
 * The numbered tiles in number order: the settlement's own tile as 1, then each pick after it.
 *
 * Picks whose tile is no longer in the territory are dropped and the rest closed up, so a territory that changed under the player never leaves a gap.
 *
 * Each tile takes the status the server stored for it. One not stored yet is Planned, except the settlement's own tile, which is Harvested since it is worked first.
 */
export function buildExpansionOrder(
  tiles: readonly TerritoryTile[],
  picks: readonly string[],
  enemyTileKeys: ReadonlySet<string> = new Set(),
  statusByTileKey: ReadonlyMap<string, ExpansionStatus> = new Map(),
): ExpansionPick[] {
  const pickableByKey = new Map(tiles.filter(isPickableTile).map((tile) => [tileKeyOf(tile), tile]));
  const settlementTile = tiles.find(isSettlementTile);
  const ordered = [...(settlementTile != null ? [settlementTile] : []), ...picks.flatMap((pick) => pickableByKey.get(pick) ?? [])];

  return ordered.map((tile, index) => ({
    tileKey: tileKeyOf(tile),
    x: tile.x,
    y: tile.y,
    number: index + 1,
    isOccupied: tile.isOccupied || enemyTileKeys.has(tileKeyOf(tile)),
    status: statusByTileKey.get(tileKeyOf(tile)) ?? (isSettlementTile(tile) ? "Harvested" : "Planned"),
  }));
}
