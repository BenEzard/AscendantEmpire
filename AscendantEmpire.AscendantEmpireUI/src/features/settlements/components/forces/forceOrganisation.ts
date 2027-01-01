import type { OrganisationStructure, OrganisationTag } from "@/features/game/advisors/military/militaryApi";
import { pluralise } from "@/util/pluralise";

/** One tier of a commissioned organisation. Tier N can be no larger than rank N may lead. */
export interface OrganisationTierSize {
  name: string;
  namePlural: string;
  /** How many of the tier below it holds; for the bottom tier, its troops. */
  multiplier: number;
  /** The troops in one formation of this tier. */
  size: number;
}

/** How a unit's Forces are sized. See docs/design/units/military-organisation.md. */
export type ForceOrganisation =
  | {
      kind: "commissioned";
      /** Smallest first, as the player has defined them. */
      tiers: readonly OrganisationTierSize[];
    }
  | { kind: "unled"; baseSize: number; defaultSize: number; maximumSize: number; countsTowardsCommandLimit: boolean };

export type CommissionedOrganisation = Extract<ForceOrganisation, { kind: "commissioned" }>;

/** The tiers the player can field. Stops at the first one over its rank's limit, since every tier above contains it. */
export function toCommissionedOrganisation(structure: OrganisationStructure): CommissionedOrganisation {
  const tiers: OrganisationTierSize[] = [];
  let size = 1;

  for (const { tierIndex, name, namePlural, multiplier } of [...structure.tiers].sort((left, right) => left.tierIndex - right.tierIndex).slice(0, structure.maxTiers)) {
    size *= multiplier;

    if (size > (structure.rankMaxSoldiers[tierIndex - 1] ?? Infinity)) {
      break;
    }

    tiers.push({ name, namePlural: namePlural ?? pluralise(name), multiplier, size });
  }

  return { kind: "commissioned", tiers };
}

export function toUnledOrganisation(tag: OrganisationTag): ForceOrganisation {
  const baseSize = tag.unledBaseSize ?? 1;

  return {
    kind: "unled",
    baseSize,
    defaultSize: tag.unledDefaultSize ?? baseSize,
    maximumSize: tag.unledMaxSize ?? baseSize,
    countsTowardsCommandLimit: tag.countsTowardsCommandLimit,
  };
}

/** The size every other is a multiple of: the smallest formation when commissioned, the base when unled. Undefined when the player's officers can lead no formation. */
export function smallestForceSize(organisation: ForceOrganisation): number | undefined {
  return organisation.kind === "unled" ? organisation.baseSize : organisation.tiers[0]?.size;
}

/**
 * Every size a Force may be recruited at, smallest first.
 *
 * The server has to agree: see CommandTroopLimits.IsCommissionedSizeAllowed and UnledSpawnRules.
 *
 * @param room The most troops it can bring to its Command, from `roomFor`.
 */
export function legalForceSizes(organisation: ForceOrganisation, room: number): readonly number[] {
  const smallest = smallestForceSize(organisation);

  if (smallest == null) {
    return [];
  }

  const largest = organisation.kind === "unled" ? Math.min(organisation.maximumSize, room) : room;

  return Array.from({ length: Math.floor(largest / smallest) }, (_unused, index) => (index + 1) * smallest);
}

/** The wanted number of troops rounded down to one of `sizes`, or the smallest of them when it is below them all. Zero when there are none. */
export function largestSizeWithin(sizes: readonly number[], wantedTroops: number): number {
  return sizes.filter((size) => size <= wantedTroops).at(-1) ?? sizes[0] ?? 0;
}

/** The size offered before the player chooses one. */
export function defaultForceSize(organisation: ForceOrganisation): number {
  return organisation.kind === "unled" ? organisation.defaultSize : (smallestForceSize(organisation) ?? 0);
}
