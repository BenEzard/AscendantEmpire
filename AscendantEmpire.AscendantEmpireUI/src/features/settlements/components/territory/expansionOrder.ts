import type { ExpansionStatus, SettlementExpansionOrder, TileSelection } from "@/features/settlements/api/settlementExpansionOrderApi";
import type { TerritoryTile } from "@/features/settlements/api/settlementTerritoryApi";

import { tileKeyOf } from "./resourceTableModel";

export const EXPANSION_STATUS_LABELS: Record<ExpansionStatus, string> = {
  Planned: "Planned",
  PartiallyHarvested: "Partially Harvested",
  Harvested: "Harvested",
};

/** Which tiles after the settlement's own are the player's, the game's and never to be worked, each by its tile's `"x,y"`. The first two are in order. */
export interface ExpansionPlan {
  player: readonly string[];
  auto: readonly string[];
  excluded: readonly string[];
}

export const EMPTY_PLAN: ExpansionPlan = { player: [], auto: [], excluded: [] };

/** One tile of the Expansion order, by its tile's world coordinates. */
export interface ExpansionPick {
  tileKey: string;
  x: number;
  y: number;
  selection: TileSelection;
  /** The player's number for the tile, or null where it is not one of theirs. */
  number: number | null;
  /** Another player's force stands on the tile, as the Resources table judges it. */
  isOccupied: boolean;
  status: ExpansionStatus;
}

/** The settlement's own tile, which always holds 1. Offsets are taken from it, so it is the one at 0,0. */
export function isSettlementTile(tile: Pick<TerritoryTile, "offsetX" | "offsetY">): boolean {
  return tile.offsetX === 0 && tile.offsetY === 0;
}

/** Whether the player can choose what happens to the tile: the settlement's other territory tiles, but neither the ring around them nor the settlement's own tile. */
export function isPickableTile(tile: Pick<TerritoryTile, "isTerritory" | "offsetX" | "offsetY">): boolean {
  return tile.isTerritory && !isSettlementTile(tile);
}

/** The plan the server holds. Its own tile is left out, since nothing about it can be chosen. */
export function planOfOrder(order: SettlementExpansionOrder): ExpansionPlan {
  const keysOf = (selection: TileSelection) => order.tiles.filter((tile) => tile.order !== 1 && tile.selection === selection).map(tileKeyOf);

  return { player: keysOf("Player"), auto: keysOf("Auto"), excluded: keysOf("Excluded") };
}

/** The plan without any tile the territory has since lost, which the server would refuse. */
export function planWithinTerritory(plan: ExpansionPlan, tiles: readonly TerritoryTile[]): ExpansionPlan {
  const pickableKeys = new Set(tiles.filter(isPickableTile).map(tileKeyOf));
  const within = (tileKeys: readonly string[]) => tileKeys.filter((tileKey) => pickableKeys.has(tileKey));

  return { player: within(plan.player), auto: within(plan.auto), excluded: within(plan.excluded) };
}

/** What is chosen for a tile. One in none of the lists is the game's to choose. */
export function selectionOf(plan: ExpansionPlan, tileKey: string): TileSelection {
  if (plan.player.includes(tileKey)) {
    return "Player";
  }

  return plan.excluded.includes(tileKey) ? "Excluded" : "Auto";
}

/**
 * The plan after the player chooses what happens to a tile, or the same plan where that is already chosen.
 *
 * <remarks>
 * Matches what the server saves: a tile of the player's handed back to the game goes after the game's own, while an excluded one is only cleared, for the next
 * harvest to pick on merit.
 * </remarks>
 */
export function chooseTile(plan: ExpansionPlan, tileKey: string, selection: TileSelection): ExpansionPlan {
  const previous = selectionOf(plan, tileKey);

  if (previous === selection) {
    return plan;
  }

  const without = (tileKeys: readonly string[]) => tileKeys.filter((key) => key !== tileKey);
  const next = { player: without(plan.player), auto: without(plan.auto), excluded: without(plan.excluded) };

  switch (selection) {
    case "Player":
      return { ...next, player: [...next.player, tileKey] };
    case "Excluded":
      return { ...next, excluded: [...next.excluded, tileKey] };
    case "Auto":
      return previous === "Player" ? { ...next, auto: [...next.auto, tileKey] } : next;
  }
}

/**
 * The settlement's own tile as 1, the player's tiles numbered after it, then the game's and the excluded ones with no number.
 *
 * Each tile takes the status the server stored for it. One not stored yet is Planned, except the settlement's own tile, which is Harvested since it is worked first.
 */
export function buildExpansionOrder(
  tiles: readonly TerritoryTile[],
  plan: ExpansionPlan,
  enemyTileKeys: ReadonlySet<string> = new Set(),
  statusByTileKey: ReadonlyMap<string, ExpansionStatus> = new Map(),
): ExpansionPick[] {
  const held = planWithinTerritory(plan, tiles);
  const tileByKey = new Map(tiles.map((tile) => [tileKeyOf(tile), tile]));
  const settlementTile = tiles.find(isSettlementTile);

  function toPick(tile: TerritoryTile, selection: TileSelection, number: number | null): ExpansionPick {
    const tileKey = tileKeyOf(tile);

    return {
      tileKey,
      x: tile.x,
      y: tile.y,
      selection,
      number,
      isOccupied: tile.isOccupied || enemyTileKeys.has(tileKey),
      status: statusByTileKey.get(tileKey) ?? (isSettlementTile(tile) ? "Harvested" : "Planned"),
    };
  }

  return [
    ...(settlementTile != null ? [toPick(settlementTile, "Player", 1)] : []),
    ...held.player.map((tileKey, index) => toPick(tileByKey.get(tileKey)!, "Player", index + 2)),
    ...held.auto.map((tileKey) => toPick(tileByKey.get(tileKey)!, "Auto", null)),
    ...held.excluded.map((tileKey) => toPick(tileByKey.get(tileKey)!, "Excluded", null)),
  ];
}
