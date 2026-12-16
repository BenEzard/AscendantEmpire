import { http } from "@/api/http";
import type { BiomeType } from "@/types/map/Biome";
import type { CampaignMapGeographyType } from "@/types/map/Geography";
import { RIVER_EDGES, type RiverWidth, type TileRivers } from "@/types/map/Rivers";

/** One structure standing on a territory or ring tile. */
export interface TerritoryStructure {
  /** The kind's catalogue code, which the artwork is keyed on. */
  structureCode: string;
  settlementName: string | null;
  completionPercent: number;
}

/**
 * The player's yield of every tile resource on one tile, in whole units. Null means the biome does not have the resource, which is not the same as 0.
 *
 * Out of sight on wild land nothing taken can be known, so the food figures there are the undepleted yield and `isEstimated` says so.
 */
export interface TerritoryYields {
  forage: number | null;
  hunt: number | null;
  fish: number | null;
  fodder: number | null;
  wood: number | null;
  stone: number | null;
  bone: number | null;
  isEstimated: boolean;
}

/**
 * One tile of a settlement's territory, or of the ring around it that it could take next.
 *
 * Everything about the ground is null on a tile the player has never explored. Ring tiles follow the campaign map's fog; territory tiles are the player's own
 * and always come in full.
 */
export interface TerritoryTile {
  /** World coordinates, which map resources, remembered structures and river curves are keyed on. */
  x: number;
  y: number;
  /** Where the tile sits relative to the settlement's own tile, already the short way round any wrapping edge. The grid is laid out by these. */
  offsetX: number;
  offsetY: number;
  isTerritory: boolean;
  isExplored: boolean;
  isObserved: boolean;
  biomeType: BiomeType | null;
  geographyType: CampaignMapGeographyType | null;
  rivers: TileRivers | null;
  /** Who holds the tile, where the player is entitled to know. Null otherwise, and for unowned ground. */
  ownerPlayerId: number | null;
  isOccupied: boolean;
  structures: TerritoryStructure[];
  yields: TerritoryYields | null;
}

export interface SettlementTerritory {
  settlementId: number;
  originX: number;
  originY: number;
  tiles: TerritoryTile[];
}

type TerritoryTileWireDto = Partial<{
  x: number;
  y: number;
  offsetX: number;
  offsetY: number;
  isTerritory: boolean;
  isExplored: boolean;
  isObserved: boolean;
  biomeTypeId: BiomeType | null;
  campaignMapGeographyTypeId: CampaignMapGeographyType | null;
  rivers: Partial<Record<(typeof RIVER_EDGES)[number], RiverWidth>> | null;
  ownerPlayerId: number | null;
  isOccupied: boolean;
  structures: Partial<TerritoryStructure>[] | null;
  yields: Partial<TerritoryYields> | null;
}>;

type SettlementTerritoryWireDto = Partial<{
  settlementId: number;
  originX: number;
  originY: number;
  tiles: TerritoryTileWireDto[] | null;
}>;

function normalizeRivers(rivers: TerritoryTileWireDto["rivers"]): TileRivers | null {
  if (rivers == null) {
    return null;
  }

  return { north: rivers.north ?? "None", east: rivers.east ?? "None", south: rivers.south ?? "None", west: rivers.west ?? "None" };
}

function normalizeYields(yields: TerritoryTileWireDto["yields"]): TerritoryYields | null {
  if (yields == null) {
    return null;
  }

  return {
    forage: yields.forage ?? null,
    hunt: yields.hunt ?? null,
    fish: yields.fish ?? null,
    fodder: yields.fodder ?? null,
    wood: yields.wood ?? null,
    stone: yields.stone ?? null,
    bone: yields.bone ?? null,
    isEstimated: yields.isEstimated ?? false,
  };
}

export function normalizeTerritoryTile(tile: TerritoryTileWireDto): TerritoryTile {
  return {
    x: tile.x ?? 0,
    y: tile.y ?? 0,
    offsetX: tile.offsetX ?? 0,
    offsetY: tile.offsetY ?? 0,
    isTerritory: tile.isTerritory ?? false,
    isExplored: tile.isExplored ?? false,
    isObserved: tile.isObserved ?? false,
    biomeType: tile.biomeTypeId ?? null,
    geographyType: tile.campaignMapGeographyTypeId ?? null,
    rivers: normalizeRivers(tile.rivers),
    ownerPlayerId: tile.ownerPlayerId ?? null,
    isOccupied: tile.isOccupied ?? false,
    structures: (tile.structures ?? [])
      .filter((structure) => structure.structureCode)
      .map((structure) => ({
        structureCode: structure.structureCode!,
        settlementName: structure.settlementName ?? null,
        completionPercent: structure.completionPercent ?? 0,
      })),
    yields: normalizeYields(tile.yields),
  };
}

/** The tiles one of the player's settlements owns, and the ring around them. The game and player come from the game token. */
export async function getSettlementTerritory(settlementId: number): Promise<SettlementTerritory> {
  const { data } = await http.get<SettlementTerritoryWireDto>(`/settlements/${settlementId}/territory`);

  return {
    settlementId: data.settlementId ?? settlementId,
    originX: data.originX ?? 0,
    originY: data.originY ?? 0,
    tiles: (data.tiles ?? []).map(normalizeTerritoryTile),
  };
}
