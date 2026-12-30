import type { PlayerMapResource } from "@/features/map/api/playerMapResourceApi";
import type { TerritoryTile, TerritoryYields } from "@/features/settlements/api/settlementTerritoryApi";
import { formatCompactAmount, formatEstimatedAmount } from "@/util/number";

const YIELD_LABELS: { key: keyof Omit<TerritoryYields, "isEstimated">; name: string }[] = [
  { key: "forage", name: "Forage" },
  { key: "hunt", name: "Hunt" },
  { key: "fish", name: "Fish" },
  { key: "fodder", name: "Fodder" },
  { key: "wood", name: "Wood" },
  { key: "stone", name: "Stone" },
  { key: "bone", name: "Bone" },
];

/** The yields a tile has, as one line, tilded when they are estimated. Null when it has none. */
function describeYields(yields: TerritoryYields): string | null {
  const present = YIELD_LABELS.filter(({ key }) => yields[key] != null);
  const format = yields.isEstimated ? formatEstimatedAmount : formatCompactAmount;

  if (present.length === 0) {
    return null;
  }

  return `Yields${yields.isEstimated ? " (estimated, out of sight)" : ""}: ${present.map(({ key, name }) => `${name} ${format(yields[key]!)}`).join(", ")}`;
}

export interface TileDescriptionSource {
  tile: TerritoryTile;
  biomeName: string | undefined;
  geographyName: string | undefined;
  mapResources: readonly PlayerMapResource[];
  isOccupied: boolean;
  hasEnemyForce: boolean;
  /** Who owns the tile, where it is a rival. */
  rivalName?: string;
  /** The structure last seen on a tile now out of sight. */
  rememberedStructureCode?: string;
}

/** What the player knows of a tile, a line for each fact, as its tooltip and the Expansion Plans details show it. */
export function describeTile({
  tile,
  biomeName,
  geographyName,
  mapResources,
  isOccupied,
  hasEnemyForce,
  rivalName,
  rememberedStructureCode,
}: TileDescriptionSource): string[] {
  if (!tile.isExplored) {
    return ["Unexplored"];
  }

  const lines = [
    [biomeName, geographyName].filter(Boolean).join(", "),
    !tile.isObserved && !tile.isTerritory ? "Out of sight" : null,
    rivalName != null ? `Owned by ${rivalName}` : null,
    isOccupied ? "Occupied: not harvested" : null,
    hasEnemyForce ? "Enemy force" : null,
    ...tile.structures.map((structure) => structure.settlementName ?? structure.structureCode),
    rememberedStructureCode != null ? `Last seen: ${rememberedStructureCode}` : null,
    mapResources.length > 0
      ? `MapResources: ${mapResources.map((resource) => `${resource.displayName}${resource.estimatedQuantity != null ? ` (${formatEstimatedAmount(resource.estimatedQuantity)})` : ""}`).join(", ")}`
      : null,
    tile.yields != null ? describeYields(tile.yields) : null,
  ];

  return lines.filter((line): line is string => Boolean(line));
}
