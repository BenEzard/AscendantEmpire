import type { OrganisationStructure, OrganisationTag } from "@/features/game/advisors/military/militaryApi";
import type { DomainType } from "@/features/unitdesign/types/UnitComponent";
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

/** How a unit's Forces are sized and led. See docs/design/units/military-organisation.md. */
export type ForceOrganisation =
  | {
      kind: "commissioned";
      movementDomain: DomainType | null;
      /** Smallest first, as the player has defined them. */
      tiers: readonly OrganisationTierSize[];
      /** Index 0 is rank level 1. */
      rankTitles: readonly string[];
      /** The most troops each of those ranks may lead. Null is no limit. */
      rankMaxSoldiers: readonly (number | null)[];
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

  return { kind: "commissioned", movementDomain: structure.movementDomain, tiers, rankTitles: structure.rankTitles, rankMaxSoldiers: structure.rankMaxSoldiers };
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

/** Every size a Force may be recruited at, smallest first: the tier sizes when commissioned, any multiple of the base when unled. */
export function legalForceSizes(organisation: ForceOrganisation): readonly number[] {
  if (organisation.kind === "commissioned") {
    return organisation.tiers.map((tier) => tier.size);
  }

  const { baseSize, maximumSize } = organisation;

  return Array.from({ length: Math.floor(maximumSize / baseSize) }, (_unused, index) => (index + 1) * baseSize);
}

/** The size offered before the player chooses one. */
export function defaultForceSize(organisation: ForceOrganisation): number {
  return organisation.kind === "unled" ? organisation.defaultSize : (organisation.tiers[0]?.size ?? 0);
}
