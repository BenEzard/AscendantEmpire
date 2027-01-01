// Which officer leads each Force of a split on the campaign map, and nothing else: no React, no API, no rendering.
//
// The server has to agree: see OfficerDivision. The rules are in docs/design/units/military-organisation.md, "Splitting and merging".

import type { SplitOfficer } from "@/features/game/api/splitForceApi";
import type { ChainOfficer } from "@/features/settlements/components/forces/officerChain";

/** A Unit in one of the groups, or a part cut from one. */
export interface PieceToLead {
  id: number;
  unitInstanceId: number;
  /** Its Unit Type. */
  unitTemplateId: number;
  /** At full strength. Zero when its organisation does not count towards the limit. */
  countedTroops: number;
  isCommissioned: boolean;
}

/** The officers who go with one group. */
export interface GroupOfficers {
  officers: ChainOfficer[];
  /** True when the group needs an officer and none can lead it. */
  isLeaderless: boolean;
}

type Group = readonly PieceToLead[];

/** The only rank whose officers are held to one Unit Type. */
const LOWEST_LEVEL = 1;

/** Shares the officers between the groups, finding each group with commissioned Units a leader whenever that is possible. */
export function divideOfficers(officers: readonly SplitOfficer[], groups: readonly Group[]): GroupOfficers[] {
  const groupIndexByLeaderId = assignLeaders(officers, groups);
  const leadingIndexes = new Set(groupIndexByLeaderId.values());

  return groups.map((group, groupIndex) => {
    const isLeaderless = group.some((piece) => piece.isCommissioned) && !leadingIndexes.has(groupIndex);
    const members = officers.filter((officer) => findGroup(officer, officers, groupIndexByLeaderId) === groupIndex);

    return { officers: dealTroops(members, group, (officer) => groupIndexByLeaderId.has(officer.id)), isLeaderless };
  });
}

/** The group the fewest officers can lead goes first, so any of them can lead all the later ones, and taking them never costs a later group its officer. */
function assignLeaders(officers: readonly SplitOfficer[], groups: readonly Group[]): ReadonlyMap<number, number> {
  const groupIndexByLeaderId = new Map<number, number>();

  const hardestFirst = groups
    .map((group, index) => ({ group, index, troops: countTroops(group), candidates: officers.filter((officer) => canLead(officer, group)) }))
    .filter(({ group }) => group.some((piece) => piece.isCommissioned))
    .sort((left, right) => left.candidates.length - right.candidates.length || right.troops - left.troops || left.index - right.index);

  for (const { group, index, candidates } of hardestFirst) {
    const [leader] = candidates
      .filter((officer) => !groupIndexByLeaderId.has(officer.id))
      .map((officer) => ({
        id: officer.id,
        // The commander goes before everybody, then the most junior.
        seniority: officer.superiorOfficerId == null ? -1 : Math.min(limitOf(officer), Number.MAX_SAFE_INTEGER),
        alreadyLed: countTroopsAlreadyLed(officer, officers, group),
        ledDirectly: officer.units.reduce((total, { troops }) => total + troops, 0),
        isLeaving: isLeavingWithASuperior(officer, officers, groupIndexByLeaderId),
      }))
      .sort(
        (left, right) =>
          left.seniority - right.seniority ||
          right.alreadyLed - left.alreadyLed ||
          // Of those alike, the one who leaves the fewest troops behind.
          left.ledDirectly - right.ledDirectly ||
          Number(left.isLeaving) - Number(right.isLeaving) ||
          left.id - right.id,
      );

    if (leader != null) {
      groupIndexByLeaderId.set(leader.id, index);
    }
  }

  return groupIndexByLeaderId;
}

/** Each officer keeps those of their soldiers that are still with them, and the leader takes the rest. */
function dealTroops(members: readonly SplitOfficer[], group: Group, isLeader: (officer: SplitOfficer) => boolean): ChainOfficer[] {
  const undealt = group.map((piece) => (piece.isCommissioned ? piece.countedTroops : 0));
  const leaderFirst = [...members].sort((left, right) => Number(isLeader(right)) - Number(isLeader(left)) || left.id - right.id);
  const troopsByOfficerId = new Map(leaderFirst.map((officer) => [officer.id, group.map(() => 0)]));

  function deal(officerId: number, most: number, isTheirs: (piece: PieceToLead) => boolean) {
    let remaining = most;

    group.forEach((piece, index) => {
      if (isTheirs(piece)) {
        const taken = Math.min(undealt[index], remaining);
        troopsByOfficerId.get(officerId)![index] += taken;
        undealt[index] -= taken;
        remaining -= taken;
      }
    });
  }

  for (const officer of leaderFirst) {
    officer.units.forEach(({ unitInstanceId, troops }) => deal(officer.id, troops, (piece) => piece.unitInstanceId === unitInstanceId));
  }

  if (leaderFirst.length > 0 && isLeader(leaderFirst[0])) {
    deal(leaderFirst[0].id, Infinity, () => true);
  }

  return leaderFirst.map((officer) => ({
    id: officer.id,
    superiorId: isLeader(officer) ? null : officer.superiorOfficerId,
    movementDomain: officer.movementDomain,
    level: officer.level,
    title: officer.title,
    led: troopsByOfficerId.get(officer.id)!.map((troops, index) => ({ forceId: group[index].id, troops })).filter(({ troops }) => troops > 0),
  }));
}

/** Everybody not leading a group stays with the nearest superior who is. */
function findGroup(officer: SplitOfficer, officers: readonly SplitOfficer[], groupIndexByLeaderId: ReadonlyMap<number, number>): number {
  const leader = [officer, ...superiorsOf(officer, officers)].find(({ id }) => groupIndexByLeaderId.has(id));

  return leader == null ? 0 : groupIndexByLeaderId.get(leader.id)!;
}

/** Whether a superior below the commander is already leading a group of their own. */
function isLeavingWithASuperior(officer: SplitOfficer, officers: readonly SplitOfficer[], groupIndexByLeaderId: ReadonlyMap<number, number>): boolean {
  return superiorsOf(officer, officers).some(({ id, superiorOfficerId }) => superiorOfficerId != null && groupIndexByLeaderId.has(id));
}

/** Nearest first. */
function superiorsOf(officer: SplitOfficer, officers: readonly SplitOfficer[]): SplitOfficer[] {
  const superior = officers.find(({ id }) => id === officer.superiorOfficerId);

  return superior == null ? [] : [superior, ...superiorsOf(superior, officers)];
}

/** How many of the group's troops the officer leads now, directly or through juniors. */
function countTroopsAlreadyLed(officer: SplitOfficer, officers: readonly SplitOfficer[], group: Group): number {
  const direct = officer.units.map(({ unitInstanceId, troops }) => Math.min(troops, countTroops(group.filter((piece) => piece.unitInstanceId === unitInstanceId))));
  const throughJuniors = officers.filter(({ superiorOfficerId }) => superiorOfficerId === officer.id).map((junior) => countTroopsAlreadyLed(junior, officers, group));

  return [...direct, ...throughJuniors].reduce((total, troops) => total + troops, 0);
}

/** Whether the officer's limit covers the group. One of the lowest rank can also lead only one Unit Type. */
function canLead(officer: SplitOfficer, group: Group): boolean {
  const unitTypes = new Set(group.filter((piece) => piece.isCommissioned).map((piece) => piece.unitTemplateId));

  return limitOf(officer) >= countTroops(group) && (officer.level > LOWEST_LEVEL || unitTypes.size <= 1);
}

function countTroops(group: Group): number {
  return group.reduce((total, piece) => total + piece.countedTroops, 0);
}

function limitOf({ maxSoldiers }: SplitOfficer): number {
  return maxSoldiers ?? Infinity;
}
