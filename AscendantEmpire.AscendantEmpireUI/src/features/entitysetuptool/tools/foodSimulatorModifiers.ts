import type { BiomeType } from "@/types/map/Biome";
import type { ExtractionMethod } from "@/types/map/MapResource";
import type { FoodSimulationTrial } from "../api/foodSimulatorApi";
import type { TileResource } from "../api/technologyApi";

export type ModifierKind = "yield" | "labour" | "takeRate" | "patchYield";

/** One hand-entered bonus as the page edits it. Which targets are read depends on the kind. */
export interface TrialModifier {
  id: number;
  kind: ModifierKind;
  fromRound: number;
  resource: TileResource;
  mapResourceTypeId: number;
  /** Null for every Biome. */
  biome: BiomeType | null;
  /** Null for every method. */
  method: ExtractionMethod | null;
  /** Not read for a patch yield, whose base is 0. */
  flat: number;
  /** For a patch yield, the most the bonus can be. */
  percent: number;
}

/** The part of a trial the hand-entered bonuses make up. */
export function toTrialModifiers(
  modifiers: TrialModifier[],
): Pick<FoodSimulationTrial, "yieldModifiers" | "labourModifiers" | "takeRateModifiers" | "patchYieldModifiers"> {
  const ofKind = (kind: ModifierKind) => modifiers.filter((modifier) => modifier.kind === kind);

  return {
    yieldModifiers: ofKind("yield").map(({ fromRound, resource, biome, flat, percent }) => ({ fromRound, resource, biome, flat, percent })),
    labourModifiers: ofKind("labour").map(({ fromRound, biome, flat, percent }) => ({ fromRound, biome, flat, percent })),
    takeRateModifiers: ofKind("takeRate").map(({ fromRound, method, flat, percent }) => ({ fromRound, method, flat, percent })),
    patchYieldModifiers: ofKind("patchYield").map(({ fromRound, mapResourceTypeId, biome, percent }) => ({
      fromRound,
      mapResourceTypeId,
      biome,
      geography: null,
      maximumBonusPercent: percent,
    })),
  };
}
