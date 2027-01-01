import type { OfficerRank } from "@/features/game/advisors/military/militaryApi";
import type { DomainType } from "@/features/unitdesign/types/UnitComponent";

import type { ForceOrganisation } from "./forceOrganisation";
import type { HierarchyForce } from "./hierarchyTree";
import type { UnlockedUnitTemplate } from "./unitTemplates";

/** The ranks the player has unlocked and in use, lowest first, for each movement domain. */
export type RanksInUse = ReadonlyMap<DomainType, readonly OfficerRank[]>;

export const NO_RANKS: RanksInUse = new Map();

type DesignDomain = Pick<UnlockedUnitTemplate, "movementDomain">;
type SizedForce = Pick<HierarchyForce, "organisation" | "troops">;

export function toRanksInUse(ranks: readonly OfficerRank[]): RanksInUse {
  const ranksByDomain = new Map<DomainType, OfficerRank[]>();

  for (const rank of ranks.filter(({ isUnlocked, inUse }) => isUnlocked && inUse).sort((left, right) => left.level - right.level)) {
    ranksByDomain.set(rank.movementDomain, [...(ranksByDomain.get(rank.movementDomain) ?? []), rank]);
  }

  return ranksByDomain;
}

/**
 * The most troops a Command of these designs can hold, or null for no limit.
 *
 * The server has to agree, here and in `countTroops`: see CommandTroopLimits.
 */
export function troopLimitFor(designs: readonly DesignDomain[], ranks: RanksInUse): number | null {
  const limits = designs.map(({ movementDomain }) => ranks.get(movementDomain)?.at(-1)?.maxSoldiers ?? null).filter((limit) => limit != null);

  return limits.length === 0 ? null : Math.min(...limits);
}

/** The troops that use up the limit, at full strength. */
export function countTroops(forces: readonly SizedForce[]): number {
  return forces.filter(({ organisation }) => countsTowardsLimit(organisation)).reduce((total, { troops }) => total + troops, 0);
}

/** The most troops one more Force of this design can bring to a Command. Infinite for one that doesn't count. */
export function roomFor(template: DesignDomain, organisation: ForceOrganisation, forces: readonly HierarchyForce[], ranks: RanksInUse): number {
  const limit = troopLimitFor([template, ...forces.map((force) => force.template)], ranks);
  const room = limit == null ? Infinity : limit - countTroops(forces);

  if (room < 0) {
    return 0;
  }

  if (!countsTowardsLimit(organisation)) {
    return Infinity;
  }

  return limit == null ? highestLimit(ranks.get(template.movementDomain) ?? []) : room;
}

/** The sizes on offer have to end somewhere when the top rank has no limit, so they end at what the rank below may lead. */
function highestLimit(ranks: readonly OfficerRank[]): number {
  return Math.max(0, ...ranks.map(({ maxSoldiers }) => maxSoldiers ?? 0));
}

function countsTowardsLimit(organisation: ForceOrganisation): boolean {
  return organisation.kind === "commissioned" || organisation.countsTowardsCommandLimit;
}
