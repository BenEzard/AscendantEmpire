import type { OfficerRank } from "@/features/game/advisors/military/militaryApi";
import { pluralise } from "@/util/pluralise";

import { countTroops, type RanksInUse } from "./commandTroopLimit";
import type { HierarchyForce } from "./hierarchyTree";

/** An officer of a Command, whether it exists yet or is still being put together. */
export interface ChainOfficer extends Pick<OfficerRank, "movementDomain" | "level" | "title"> {
  id: number;
  /** Null for the commander. */
  superiorId: number | null;
  /** The troops led directly, and not through a junior, at full strength. */
  led: readonly { forceId: number; troops: number }[];
}

/** The officers of one rank, as a line on the Command's card. */
export interface OfficerLine extends Pick<OfficerRank, "movementDomain" | "level" | "title"> {
  count: number;
  /** What each of them leads, a line for each that differs. */
  tooltip: string;
}

/**
 * The officers a Command of these Forces would be given, commander first. Empty when all of them are unled.
 *
 * The server has to agree: see OfficerChain.
 */
export function buildOfficerChain(forces: readonly HierarchyForce[], ranksInUse: RanksInUse): ChainOfficer[] {
  const domains = forces.filter(({ organisation }) => organisation.kind === "commissioned").map(({ template }) => template.movementDomain);
  // Only ships and submarines can share a Command, and the ships' officers lead both.
  const ranks = ranksInUse.get(domains.includes("Water") ? "Water" : domains[0]) ?? [];

  if (ranks.length === 0) {
    return [];
  }

  const officers: ChainOfficer[] = [];
  const undealt = forces.map((force) => ({ forceId: force.id, troops: countTroops([force]) })).filter(({ troops }) => troops > 0);
  const countedTroops = countTroops(forces);
  const lowestCovering = ranks.findIndex(({ maxSoldiers }) => maxSoldiers == null || maxSoldiers >= countedTroops);

  appoint(null, lowestCovering < 0 ? ranks.length - 1 : lowestCovering, countedTroops);

  return officers;

  function appoint(superiorId: number | null, rankIndex: number, troops: number) {
    const { movementDomain, level, title } = ranks[rankIndex];
    const id = officers.length + 1;
    const juniorLimit = ranks[rankIndex - 1]?.maxSoldiers ?? Infinity;

    if (troops <= juniorLimit) {
      officers.push({ id, superiorId, movementDomain, level, title, led: deal(troops) });

      return;
    }

    officers.push({ id, superiorId, movementDomain, level, title, led: [] });

    const juniorCount = Math.ceil(troops / juniorLimit);

    for (let index = 0; index < juniorCount; index++) {
      appoint(id, rankIndex - 1, Math.floor(troops / juniorCount) + (index < troops % juniorCount ? 1 : 0));
    }
  }

  function deal(troops: number) {
    const dealt: { forceId: number; troops: number }[] = [];
    let remaining = troops;

    while (remaining > 0) {
      const [next] = undealt;
      const taken = Math.min(remaining, next.troops);
      dealt.push({ forceId: next.forceId, troops: taken });
      remaining -= taken;
      next.troops -= taken;

      if (next.troops === 0) {
        undealt.shift();
      }
    }

    return dealt;
  }
}

/** A line for each rank, most senior first. */
export function toOfficerLines(officers: readonly ChainOfficer[], forces: readonly HierarchyForce[]): OfficerLine[] {
  const levels = [...new Set(officers.map(({ level }) => level))].sort((left, right) => right - left);

  return levels.map((level) => {
    const peers = officers.filter((officer) => officer.level === level);
    const { movementDomain, title } = peers[0];
    const countByDescription = countEach(peers.map((officer) => describeLed(officer, officers, forces)), () => 1);

    return {
      movementDomain,
      level,
      title,
      count: peers.length,
      tooltip: [...countByDescription].map(([description, count]) => (count === 1 ? `Leads ${description}` : `${count} each lead ${description}`)).join("\n"),
    };
  });
}

/** "2 Lieutenants", "40 Infantry, 4 Archers". */
function describeLed(officer: ChainOfficer, officers: readonly ChainOfficer[], forces: readonly HierarchyForce[]): string {
  const juniorTitles = officers.filter(({ superiorId }) => superiorId === officer.id).map(({ title }) => title);
  const unitNames = officer.led.map(({ forceId }) => forces.find(({ id }) => id === forceId)?.template.displayName ?? "troops");

  const parts = [
    ...[...countEach(juniorTitles, () => 1)].map(([title, count]) => `${count} ${count === 1 ? title : pluralise(title)}`),
    ...[...countEach(unitNames, (index) => officer.led[index].troops)].map(([name, troops]) => `${troops.toLocaleString()} ${name}`),
  ];

  return parts.length === 0 ? "no troops" : parts.join(", ");
}

/** Adds up what each name is worth, in the order the names first appear. */
function countEach(names: readonly string[], worth: (index: number) => number): Map<string, number> {
  const totals = new Map<string, number>();
  names.forEach((name, index) => totals.set(name, (totals.get(name) ?? 0) + worth(index)));

  return totals;
}
