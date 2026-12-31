import { http } from "@/api/http";
import type { BiomeType } from "@/types/map/Biome";
import type { CampaignMapGeographyType } from "@/types/map/Geography";
import type { ExtractionMethod } from "@/types/map/MapResource";
import type { TileRivers } from "@/types/map/Rivers";
import type { TileResource } from "./technologyApi";

// The Food Resource Simulator's two read-only endpoints. Amounts are plain numbers, and every member named Percent is a percentage (25 = 25%).

/** Mirrors the backend Ration enum, sent as its member name. */
export type Ration = "Quarter" | "Half" | "ThreeQuarters" | "Full" | "Generous";

/** Mirrors the backend FoodSimulationOutcome enum, sent as its member name. */
export type FoodSimulationOutcome = "VillageNotFinished" | "VillageFinished" | "TooFewToFound" | "ConstructionAbandoned" | "Starved";

export interface FoodSimulatorBiome {
  biomeType: BiomeType;
  regenerationPercent: number | null;
  labourRequirement: number;
  /** A resource the Biome does not have is absent. */
  baseYields: { resource: TileResource; amount: number }[];
}

export interface FoodSimulatorHabitat {
  biomeType: BiomeType;
  /** Null for every Geography the Biome has no habitat of its own for. */
  geographyType: CampaignMapGeographyType | null;
  maximumQuantity: number;
  growthPercent: number;
}

export interface FoodSimulatorMapResourceType {
  id: number;
  code: string;
  /** Whether a patch holds an amount of each Asset, rather than one quantity. */
  isDistribution: boolean;
  yields: { assetId: number; amountPerUnit: number }[];
  habitats: FoodSimulatorHabitat[];
}

/** The figures the game plays with now. */
export interface FoodSimulatorValues {
  maxRounds: number;
  settlerSpawnSize: number | null;
  schedulableTechnologyIds: number[];
  biomes: FoodSimulatorBiome[];
  mapResourceTypes: FoodSimulatorMapResourceType[];
  villageBuildPoints: number;
  foodPerNewPerson: number;
  growthCapPercent: number;
  starvationSeverityPercent: number;
  rations: { ration: Ration; productivityPercent: number; fertilityPercent: number }[];
  riverPercentPerEdge: number;
  takeRates: { method: ExtractionMethod; percent: number }[];
  villageHealingPercent: number;
  wildHealingPercent: number;
  goldenAgeLengthInRounds: number;
  goldenAgeGrowthCapPercent: number;
  goldenAgeNewcomersPerRound: number;
}

export interface FoodSimulationPatch {
  mapResourceTypeId: number;
  /** Not read for a Distribution. */
  quantity: number;
  /** Read only for a Distribution. */
  amounts: { assetId: number; amount: number }[];
}

export interface FoodSimulationTile {
  biome: BiomeType;
  geography: CampaignMapGeographyType;
  rivers: TileRivers;
  patches: FoodSimulationPatch[];
}

export interface FoodSimulationScenario {
  startingTroops: number;
  startingForage: number;
  foundingTile: FoodSimulationTile;
  /** The rest of the territory in map order, row by row. */
  surroundingTiles: FoodSimulationTile[];
  foundOnRound: number;
  movesUntilFounding: boolean;
  movementLeftWhenFoundingPercent: number;
  hasGoldenAge: boolean;
  forceRation: Ration;
  civilianRation: Ration;
  technologies: { technologyId: number; fromRound: number }[];
  rounds: number;
}

/** The changes to try out. Anything absent keeps the game's current value. */
export interface FoodSimulationTrial {
  biomes: { biomeType: BiomeType; regenerationPercent?: number; labourRequirement?: number; baseYields: { resource: TileResource; amount: number }[] }[];
  mapResourceTypes: {
    mapResourceTypeId: number;
    amountsPerUnit: { assetId: number; amount: number }[];
    habitats: { biomeType: BiomeType; geographyType: CampaignMapGeographyType | null; maximumQuantity?: number; growthPercent?: number }[];
  }[];
  villageBuildPoints?: number;
  foodPerNewPerson?: number;
  growthCapPercent?: number;
  starvationSeverityPercent?: number;
  rations: { ration: Ration; productivityPercent?: number; fertilityPercent?: number }[];
  riverPercentPerEdge?: number;
  takeRates: { method: ExtractionMethod; percent: number }[];
  villageHealingPercent?: number;
  wildHealingPercent?: number;
  goldenAgeLengthInRounds?: number;
  goldenAgeGrowthCapPercent?: number;
  goldenAgeNewcomersPerRound?: number;
  yieldModifiers: { fromRound: number; resource: TileResource; biome: BiomeType | null; flat: number; percent: number }[];
  labourModifiers: { fromRound: number; biome: BiomeType | null; flat: number; percent: number }[];
  takeRateModifiers: { fromRound: number; method: ExtractionMethod | null; flat: number; percent: number }[];
  /** The run plays half of `maximumBonusPercent`, which is what the game's roll averages. */
  patchYieldModifiers: {
    fromRound: number;
    mapResourceTypeId: number;
    biome: BiomeType | null;
    geography: CampaignMapGeographyType | null;
    maximumBonusPercent: number;
  }[];
}

export interface FoodSimulationRequest {
  scenario: FoodSimulationScenario;
  trial: FoodSimulationTrial;
}

/** One Round of a run, with the people and the food as they stand at its end. All food is in rations. */
export interface FoodSimulationRound {
  roundNumber: number;
  healthy: number;
  injured: number;
  deaths: number;
  births: number;
  healed: number;
  joined: number;
  foodEaten: number;
  foodProduced: number;
  foodWasted: number;
  foodHeld: number;
  /** Null in a Round with no village meal. */
  surplus: number | null;
  spareWorkers: number;
  tilesWorked: number;
  buildProgress: number;
}

export interface FoodSimulationRun {
  outcome: FoodSimulationOutcome;
  villageFinishedOnRound: number | null;
  /** A run that ends early has no rows after that. */
  rounds: FoodSimulationRound[];
}

export interface FoodSimulationComparison {
  current: FoodSimulationRun;
  trial: FoodSimulationRun;
}

/** GET /food-simulator/values — the figures the game plays with now. */
export async function getFoodSimulatorValues(signal?: AbortSignal): Promise<FoodSimulatorValues> {
  const { data } = await http.get<FoodSimulatorValues>("/food-simulator/values", { signal });
  return data;
}

/** POST /food-simulator/comparison — plays the scenario on the current values and on the trial's. Nothing is saved. */
export async function compareFoodSimulation(request: FoodSimulationRequest): Promise<FoodSimulationComparison> {
  const { data } = await http.post<FoodSimulationComparison>("/food-simulator/comparison", request);
  return data;
}
