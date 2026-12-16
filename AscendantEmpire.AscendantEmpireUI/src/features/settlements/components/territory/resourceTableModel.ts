import type { PlayerMapResource } from "@/features/map/api/playerMapResourceApi";
import type { TerritoryTile, TerritoryYields } from "@/features/settlements/api/settlementTerritoryApi";

/** What a column's header draws: an image, or a stand-in made from the name where the resource has none. */
export type ResourceColumnIcon = { kind: "image"; src: string } | { kind: "asset"; src: string } | { kind: "standIn" };

export interface ResourceColumn {
  key: string;
  /** What the header's tooltip names it: "Forage", "Berries", "Oak". */
  name: string;
  icon: ResourceColumnIcon;
}

/** One figure in the table, tilded when it is the player's estimate rather than a known amount. */
export interface ResourceCell {
  value: number;
  isEstimated: boolean;
}

export interface ResourceRow {
  /** The tile's world coordinates as `"x,y"`, which the grid's hover reports the tile by. */
  tileKey: string;
  x: number;
  y: number;
  /** Another player's force stands on the tile, so it cannot be harvested. */
  isOccupied: boolean;
  cells: ReadonlyMap<string, ResourceCell>;
}

export interface ResourceTable {
  columns: ResourceColumn[];
  rows: ResourceRow[];
  totals: ReadonlyMap<string, ResourceCell>;
}

export function tileKeyOf(tile: { x: number; y: number }): string {
  return `${tile.x},${tile.y}`;
}

type YieldKey = keyof Omit<TerritoryYields, "isEstimated">;

/** The biome's own resources, in the order the tile toolbar gives them: food, then fodder, then materials. */
const YIELD_COLUMNS: (ResourceColumn & { yieldKey: YieldKey })[] = [
  { key: "yield:forage", yieldKey: "forage", name: "Forage", icon: { kind: "image", src: "/resources/food/apple_40px.png" } },
  { key: "yield:hunt", yieldKey: "hunt", name: "Hunt", icon: { kind: "image", src: "/resources/food/meat-02_40px.png" } },
  { key: "yield:fish", yieldKey: "fish", name: "Fish", icon: { kind: "image", src: "/resources/food/fish_40px.png" } },
  { key: "yield:fodder", yieldKey: "fodder", name: "Fodder", icon: { kind: "image", src: "/resources/other/high-grass.svg" } },
  { key: "yield:wood", yieldKey: "wood", name: "Wood", icon: { kind: "image", src: "/resources/wood/pine-log_40px.png" } },
  { key: "yield:stone", yieldKey: "stone", name: "Stone", icon: { kind: "image", src: "/resources/stone/generic-rock-pile_40px.png" } },
  { key: "yield:bone", yieldKey: "bone", name: "Bone", icon: { kind: "image", src: "/resources/other/fishbone.svg" } },
];

function addCell(cells: Map<string, ResourceCell>, key: string, value: number, isEstimated: boolean) {
  const existing = cells.get(key);

  cells.set(key, existing == null ? { value, isEstimated } : { value: existing.value + value, isEstimated: existing.isEstimated || isEstimated });
}

/**
 * The Resource view's table: a row per territory tile, and a column for every resource any of them has.
 *
 * <remarks>
 * Columns are the union across the rows rather than each row's own, so a figure always sits under the same header; a tile without a resource leaves that cell
 * empty. A distribution is broken into its assets, as the tile toolbar breaks it, since its own figure is held in them. A resource whose size the player cannot
 * make out still has its column, with no figure, rather than a 0 that would read as stripped bare. An occupied tile keeps its row but is left out of the total,
 * since the settlement cannot harvest it.
 * </remarks>
 */
export function buildResourceTable(
  tiles: readonly TerritoryTile[],
  mapResources: readonly PlayerMapResource[],
  enemyTileKeys: ReadonlySet<string> = new Set(),
): ResourceTable {
  const territory = tiles.filter((tile) => tile.isTerritory).sort((a, b) => a.offsetY - b.offsetY || a.offsetX - b.offsetX);

  const resourcesByTileKey = new Map<string, PlayerMapResource[]>();

  for (const resource of mapResources) {
    const key = tileKeyOf(resource);
    resourcesByTileKey.set(key, [...(resourcesByTileKey.get(key) ?? []), resource]);
  }

  const yieldKeysPresent = new Set<string>();
  const mapResourceColumns = new Map<string, ResourceColumn>();

  const rows: ResourceRow[] = territory.map((tile) => {
    const cells = new Map<string, ResourceCell>();

    if (tile.yields != null) {
      for (const column of YIELD_COLUMNS) {
        const value = tile.yields[column.yieldKey];

        if (value != null) {
          yieldKeysPresent.add(column.key);
          addCell(cells, column.key, value, tile.yields.isEstimated);
        }
      }
    }

    for (const resource of (resourcesByTileKey.get(tileKeyOf(tile)) ?? []).sort((a, b) => a.slot - b.slot)) {
      if (resource.assetAmounts.length > 0) {
        for (const asset of resource.assetAmounts) {
          const key = `asset:${asset.assetId}`;
          mapResourceColumns.set(key, { key, name: asset.displayName, icon: { kind: "asset", src: asset.iconPath } });
          addCell(cells, key, asset.estimatedAmount, true);
        }

        continue;
      }

      const key = `mapResource:${resource.code}`;
      mapResourceColumns.set(key, {
        key,
        name: resource.displayName,
        icon: resource.iconPath == null ? { kind: "standIn" } : { kind: "image", src: resource.iconPath },
      });

      if (resource.estimatedQuantity != null) {
        addCell(cells, key, resource.estimatedQuantity, true);
      }
    }

    return { tileKey: tileKeyOf(tile), x: tile.x, y: tile.y, isOccupied: tile.isOccupied || enemyTileKeys.has(tileKeyOf(tile)), cells };
  });

  const columns: ResourceColumn[] = [
    ...YIELD_COLUMNS.filter((column) => yieldKeysPresent.has(column.key)).map(({ key, name, icon }) => ({ key, name, icon })),
    ...[...mapResourceColumns.values()].sort((a, b) => a.name.localeCompare(b.name)),
  ];

  const totals = new Map<string, ResourceCell>();

  for (const row of rows.filter((row) => !row.isOccupied)) {
    for (const [key, cell] of row.cells) {
      addCell(totals, key, cell.value, cell.isEstimated);
    }
  }

  return { columns, rows, totals };
}
