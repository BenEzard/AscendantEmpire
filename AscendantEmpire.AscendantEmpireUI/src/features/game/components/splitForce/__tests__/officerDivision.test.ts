import type { SplitOfficer } from "@/features/game/api/splitForceApi";

import { divideOfficers, type PieceToLead } from "../officerDivision";

function officer(id: number, superiorOfficerId: number | null, maxSoldiers: number | null, units: SplitOfficer["units"] = []): SplitOfficer {
  return { id, superiorOfficerId, movementDomain: "Land", level: maxSoldiers == null || maxSoldiers > 44 ? 2 : 1, title: "Officer", maxSoldiers, units };
}

/** One piece of soldiers from each unit, of the sizes given, each unit of its own type. A size of zero is settlers, who need no officer. */
function group(...sizesByUnit: [unitInstanceId: number, size: number][]): PieceToLead[] {
  return sizesByUnit.map(([unitInstanceId, size]) => ({
    id: nextPieceId++,
    unitInstanceId,
    unitTemplateId: unitInstanceId,
    countedTroops: size,
    isCommissioned: size > 0,
  }));
}

let nextPieceId = 1;

const SIZES = [0, 10, 20, 40];
const DIVISIONS = SIZES.flatMap((first) => SIZES.flatMap((second) => SIZES.map((third) => [first, second, third])));
const CHAINS = [[], [10], [20], [40], [10, 10], [10, 20], [20, 40], [40, 100]];

describe("divideOfficers", () => {
  /** Found by trying every officer for every group. */
  function canAllBeLed(officers: readonly SplitOfficer[], groups: readonly PieceToLead[][]): boolean {
    const [next, ...others] = groups;

    if (next == null) {
      return true;
    }

    const soldiers = next.filter(({ isCommissioned }) => isCommissioned);
    const canLead = ({ level, maxSoldiers }: SplitOfficer) => (maxSoldiers ?? Infinity) >= sizeOf(next) && (level > 1 || soldiers.length <= 1);

    return soldiers.length === 0
      ? canAllBeLed(officers, others)
      : officers.some((leader) => canLead(leader) && canAllBeLed(officers.filter((other) => other !== leader), others));
  }

  function sizeOf(pieces: readonly PieceToLead[]): number {
    return pieces.reduce((total, { countedTroops }) => total + countedTroops, 0);
  }

  it.each(CHAINS.map((limits) => ({ limits })))("leads every group whenever officers under limits of $limits can, losing nobody", ({ limits }) => {
    const officers = [officer(1, null, 200), ...limits.map((limit, index) => officer(index + 2, 1, limit, [{ unitInstanceId: index + 1, troops: 10 }]))];

    const groupings = DIVISIONS.flatMap(([first, second, third]) => [
      [group([1, first]), group([2, second]), group([3, third])],
      [group([1, first]), group([2, second], [3, third])],
    ]);

    for (const groups of groupings) {
      const divided = divideOfficers(officers, groups);

      expect(divided.every(({ isLeaderless }) => !isLeaderless)).toBe(canAllBeLed(officers, groups));
      expect(divided.flatMap((part) => part.officers.map(({ id }) => id)).sort()).toEqual(officers.map(({ id }) => id));

      divided.forEach((part, index) => {
        const ledTroops = part.officers.flatMap(({ led }) => led).reduce((total, { troops }) => total + troops, 0);

        if (!part.isLeaderless) {
          expect(ledTroops).toBe(sizeOf(groups[index]));
        }
      });
    }
  });

  it.each([2, 3, 4])("sends a unit away with officer %i, who already leads it, and leaves the rest as they were", (leaderId) => {
    const officers = [officer(1, null, 220), ...[2, 3, 4].map((id) => officer(id, 1, 44, [{ unitInstanceId: id, troops: 40 }]))];
    const staying = group(...[2, 3, 4].filter((id) => id !== leaderId).map((id): [number, number] => [id, 40]));
    const leaving = group([leaderId, 40]);

    const [rest, detachment] = divideOfficers(officers, [staying, leaving]);

    expect(detachment.officers).toMatchObject([{ id: leaderId, superiorId: null, led: [{ forceId: leaving[0].id, troops: 40 }] }]);
    expect(rest.officers.map(({ superiorId, led }) => [superiorId, led.length])).toEqual([
      [null, 0],
      [1, 1],
      [1, 1],
    ]);
  });
});
