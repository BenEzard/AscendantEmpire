import type { OfficerRank } from "@/features/game/advisors/military/militaryApi";

import { countTroops, type RanksInUse } from "./commandTroopLimit";
import { smallestForceSize } from "./forceOrganisation";
import type { HierarchyForce } from "./hierarchyTree";

/** An officer of a Command, whether it exists yet or is still being put together. */
export interface ChainOfficer extends Pick<OfficerRank, "movementDomain" | "level" | "title"> {
  id: number;
  /** Null for the commander. */
  superiorId: number | null;
  /** The troops led directly, and not through a junior, at full strength. */
  led: readonly { forceId: number; troops: number }[];
}

type ForceDesign = Pick<HierarchyForce, "template" | "organisation">;

/** An officer not yet numbered, with the troops they lead directly and through juniors. */
interface Appointment {
  rank: OfficerRank;
  led: ChainOfficer["led"];
  juniors: readonly Appointment[];
  troops: number;
}

/**
 * The officers a Command of these Forces would be given, every one after their superior. Empty when all of them are unled.
 *
 * The server has to agree: see OfficerChain.
 */
export function buildOfficerChain(forces: readonly HierarchyForce[], ranksInUse: RanksInUse): ChainOfficer[] {
  const soldiers = forces.filter(isCommissioned);
  const ranks = ranksFor(soldiers, ranksInUse);

  if (soldiers.length === 0 || ranks.length === 0) {
    return [];
  }

  const countedTroops = countTroops(forces);
  const covers = ({ maxSoldiers }: OfficerRank) => countedTroops <= (maxSoldiers ?? Infinity);
  const shares = ranks.length === 1 ? [soldiers.map(({ id, troops }) => ({ forceId: id, troops }))] : shareOutByUnitType(soldiers, ranks[0]);
  let unassigned = shares.map((led) => appoint(ranks[0], led, []));

  for (let index = 1; index < ranks.length && (unassigned.length > 1 || !covers(ranks[index - 1])); index++) {
    const rank = ranks[index];
    const isCommander = index === ranks.length - 1 || covers(rank);
    const groups = isCommander ? [unassigned] : fillUp(unassigned, rank);

    // One left over alone reports straight to the next officer up.
    unassigned = groups.map((group) => (isCommander || group.length > 1 ? appoint(rank, [], group) : group[0]));
  }

  const officers: ChainOfficer[] = [];
  number(unassigned[0], null);

  return officers;

  function number({ rank: { movementDomain, level, title }, led, juniors }: Appointment, superiorId: number | null) {
    const id = officers.length + 1;
    officers.push({ id, superiorId, movementDomain, level, title, led });
    juniors.forEach((junior) => number(junior, id));
  }
}

/**
 * Whether the player has the ranks to lead these Forces together. Several Unit Types need an officer above the lowest rank.
 *
 * The server has to agree: see OfficerChain.CanLeadTogetherAsync.
 */
export function canLeadTogether(forces: readonly ForceDesign[], ranksInUse: RanksInUse): boolean {
  const soldiers = forces.filter(isCommissioned);

  return new Set(soldiers.map(({ template }) => template.id)).size <= 1 || ranksFor(soldiers, ranksInUse).length !== 1;
}

function isCommissioned({ organisation }: ForceDesign): boolean {
  return organisation.kind === "commissioned";
}

/** Only ships and submarines can share a Command, and the ships' officers lead both. */
function ranksFor(soldiers: readonly ForceDesign[], ranksInUse: RanksInUse): readonly OfficerRank[] {
  const domains = soldiers.map(({ template }) => template.movementDomain);

  return ranksInUse.get(domains.includes("Water") ? "Water" : domains[0]) ?? [];
}

function appoint(rank: OfficerRank, led: ChainOfficer["led"], juniors: readonly Appointment[]): Appointment {
  return { rank, led, juniors, troops: [...led, ...juniors].reduce((total, { troops }) => total + troops, 0) };
}

/** Divides the Forces of each Unit Type into shares of whole formations, each as large as the limit allows. */
function shareOutByUnitType(soldiers: readonly HierarchyForce[], { maxSoldiers }: OfficerRank): ChainOfficer["led"][] {
  const typeIds = [...new Set(soldiers.map(({ template }) => template.id))];

  return typeIds.flatMap((typeId) => {
    const forces = soldiers.filter(({ template }) => template.id === typeId);
    const smallest = smallestForceSize(forces[0].organisation) ?? 1;
    const capacity = maxSoldiers == null ? Infinity : Math.max(1, Math.floor(maxSoldiers / smallest)) * smallest;
    const shares: { forceId: number; troops: number }[][] = [];
    let room = 0;

    for (const { id, troops } of forces) {
      for (let remaining = troops; remaining > 0; ) {
        if (room === 0) {
          shares.push([]);
          room = capacity;
        }

        const taken = Math.min(remaining, room);
        shares[shares.length - 1].push({ forceId: id, troops: taken });
        remaining -= taken;
        room -= taken;
      }
    }

    return shares;
  });
}

/** Gathers officers in order, each group as large as the limit allows. */
function fillUp(officers: readonly Appointment[], { maxSoldiers }: OfficerRank): Appointment[][] {
  const groups: Appointment[][] = [];
  let room = 0;

  for (const officer of officers) {
    if (groups.length === 0 || officer.troops > room) {
      groups.push([]);
      room = maxSoldiers ?? Infinity;
    }

    groups[groups.length - 1].push(officer);
    room -= officer.troops;
  }

  return groups;
}
