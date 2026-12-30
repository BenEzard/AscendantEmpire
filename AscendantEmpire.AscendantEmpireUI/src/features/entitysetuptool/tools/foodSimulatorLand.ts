import type { Biome } from "@/types/map/Biome";
import type { CampaignMapGeographyType, Geography } from "@/types/map/Geography";
import type { MapResourceType } from "@/types/map/MapResource";
import type { RiverEdge, RiverWidth, TileRivers } from "@/types/map/Rivers";
import type { FoodSimulationPatch, FoodSimulationTile, FoodSimulatorHabitat, FoodSimulatorMapResourceType } from "../api/foodSimulatorApi";

// The village's territory as the simulator page draws it: a square of tiles, row by row from the north-west, founded on the middle one.

export const LAND_SIZE = 3;
export const FOUNDING_TILE_INDEX = 4;

const NO_RIVERS: TileRivers = { north: "None", east: "None", south: "None", west: "None" };

const OPPOSITE_EDGE: Record<RiverEdge, RiverEdge> = { north: "south", south: "north", east: "west", west: "east" };

function neighbourIndex(index: number, edge: RiverEdge): number | null {
  const row = Math.floor(index / LAND_SIZE);
  const column = index % LAND_SIZE;

  switch (edge) {
    case "north":
      return row > 0 ? index - LAND_SIZE : null;
    case "south":
      return row < LAND_SIZE - 1 ? index + LAND_SIZE : null;
    case "west":
      return column > 0 ? index - 1 : null;
    case "east":
      return column < LAND_SIZE - 1 ? index + 1 : null;
  }
}

/** Sets the river along one edge of a tile, and on the neighbour that shares that edge. */
export function setRiver(tiles: FoodSimulationTile[], index: number, edge: RiverEdge, width: RiverWidth): FoodSimulationTile[] {
  const neighbour = neighbourIndex(index, edge);

  return tiles.map((tile, tileIndex) => {
    if (tileIndex === index) {
      return { ...tile, rivers: { ...tile.rivers, [edge]: width } };
    }

    if (tileIndex === neighbour) {
      return { ...tile, rivers: { ...tile.rivers, [OPPOSITE_EDGE[edge]]: width } };
    }

    return tile;
  });
}

/** The Geographies the map editor could give a tile of this Biome, the plainest first. */
export function geographiesFor(biome: Biome, geographies: Geography[]): Geography[] {
  return geographies
    .filter((geography) => geography.isPaintableOnCampaignMap && geography.isWater === biome.isWater && (geography.relativeElevation <= 0 || biome.canBeElevated))
    .sort((a, b) => Math.abs(a.relativeElevation) - Math.abs(b.relativeElevation));
}

/** The habitat that covers a tile, where one naming its Geography beats one for the whole Biome. Undefined where the type cannot exist there. */
export function findHabitat(
  type: FoodSimulatorMapResourceType,
  tile: Pick<FoodSimulationTile, "biome" | "geography">,
): FoodSimulatorHabitat | undefined {
  const inBiome = type.habitats.filter((habitat) => habitat.biomeType === tile.biome);

  return inBiome.find((habitat) => habitat.geographyType === tile.geography) ?? inBiome.find((habitat) => habitat.geographyType === null);
}

/** Changes a tile's Biome or Geography, dropping any patch that cannot exist there. */
export function changeTerrain(
  tile: FoodSimulationTile,
  biome: Biome,
  geography: CampaignMapGeographyType,
  geographies: Geography[],
  typesById: Map<number, FoodSimulatorMapResourceType>,
): FoodSimulationTile {
  const allowed = geographiesFor(biome, geographies).map((option) => option.campaignMapGeographyType);
  const changed = { ...tile, biome: biome.biomeType, geography: allowed.includes(geography) ? geography : allowed[0] ?? geography };

  return {
    ...changed,
    patches: tile.patches.filter((patch) => {
      const type = typesById.get(patch.mapResourceTypeId);

      return type !== undefined && findHabitat(type, changed) !== undefined;
    }),
  };
}

export function buildLand(biome: Biome, geographies: Geography[]): FoodSimulationTile[] {
  const geography = geographiesFor(biome, geographies)[0]?.campaignMapGeographyType ?? "Flat";

  return Array.from({ length: LAND_SIZE * LAND_SIZE }, () => ({ biome: biome.biomeType, geography, rivers: NO_RIVERS, patches: [] }));
}

/**
 * A new patch, full to its habitat's maximum.
 *
 * A Distribution starts from the first of its catalogue scenarios that can appear in the Biome.
 */
export function buildPatch(type: FoodSimulatorMapResourceType, catalogueType: MapResourceType | undefined, tile: FoodSimulationTile): FoodSimulationPatch {
  const scenario = catalogueType?.distributionScenarios.find((candidate) =>
    candidate.biomeWeights.some((weight) => weight.biomeType === tile.biome && weight.weight > 0),
  );

  return {
    mapResourceTypeId: type.id,
    quantity: type.isDistribution ? 0 : findHabitat(type, tile)?.maximumQuantity ?? 0,
    amounts: type.isDistribution ? (scenario?.amounts.map(({ assetId, amount }) => ({ assetId, amount })) ?? []) : [],
  };
}
