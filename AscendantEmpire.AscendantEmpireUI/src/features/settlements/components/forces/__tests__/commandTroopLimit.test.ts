import type { DomainType } from "@/features/unitdesign/types/UnitComponent";

import { roomFor, toRanksInUse, troopLimitFor } from "../commandTroopLimit";
import { legalForceSizes, type ForceOrganisation } from "../forceOrganisation";
import type { HierarchyForce } from "../hierarchyTree";
import { toUnlockedUnitTemplates } from "../unitTemplates";
import { officerRanks } from "./officerRankFixtures";
import { templateSummary } from "./unitTemplateFixtures";

const SETTLERS: ForceOrganisation = { kind: "unled", baseSize: 25, defaultSize: 100, maximumSize: 200, countsTowardsCommandLimit: false };
const SCOUTS: ForceOrganisation = { kind: "unled", baseSize: 1, defaultSize: 1, maximumSize: 6, countsTowardsCommandLimit: true };
const LAND_RANK_1 = toRanksInUse(officerRanks("Land", [44]));

function soldiers(smallestFormation: number): ForceOrganisation {
  return { kind: "commissioned", tiers: [{ name: "Company", namePlural: "Companies", multiplier: smallestFormation, size: smallestFormation }] };
}

function force(organisation: ForceOrganisation, troops: number, movementDomain: DomainType = "Land"): HierarchyForce {
  const [template] = toUnlockedUnitTemplates([templateSummary(1, "Unit", { movementDomain })]);

  return { id: 1, template, organisation, troops };
}

/** The sizes offered for one more Unit, once these are in the Command. */
function sizesOffered(organisation: ForceOrganisation, added: readonly HierarchyForce[], ranks = LAND_RANK_1, movementDomain: DomainType = "Land") {
  return legalForceSizes(organisation, roomFor(force(organisation, 0, movementDomain).template, organisation, added, ranks));
}

describe("the sizes offered for one more Unit", () => {
  /** The server refuses anything else, by CommandTroopLimits. */
  it.each([5, 10, 22, 44, 45].flatMap((smallest) => [0, 1, 20, 34, 43, 44].map((added) => ({ smallest, added }))))(
    "are every whole number of formations of $smallest that fit beside $added troops",
    ({ smallest, added }) => {
      const expected = Array.from({ length: 44 }, (_unused, index) => index + 1).filter((size) => size % smallest === 0 && added + size <= 44);

      expect(sizesOffered(soldiers(smallest), [force(soldiers(1), added)])).toEqual(expected);
    },
  );

  it("go by the whole Command, counting scouts but not settlers, in any order", () => {
    const added = [force(SETTLERS, 200), force(soldiers(10), 20), force(SCOUTS, 4)];

    expect(sizesOffered(soldiers(10), added)).toEqual([10, 20]);
    expect(sizesOffered(soldiers(10), [...added].reverse())).toEqual([10, 20]);
  });

  it("grow again once a Unit is taken out", () => {
    const [first, second] = [force(soldiers(10), 30), force(soldiers(10), 10)];

    expect(sizesOffered(soldiers(10), [first, second])).toEqual([]);
    expect(sizesOffered(soldiers(10), [second])).toEqual([10, 20, 30]);
  });

  it("are the same for settlers in a full Command as in an empty one, while scouts only have the room that is left", () => {
    const everySettlerSize = [25, 50, 75, 100, 125, 150, 175, 200];

    expect(sizesOffered(SETTLERS, [])).toEqual(everySettlerSize);
    expect(sizesOffered(SETTLERS, [force(soldiers(44), 44)])).toEqual(everySettlerSize);
    expect(sizesOffered(SCOUTS, [force(soldiers(10), 40)])).toEqual([1, 2, 3, 4]);
    expect(sizesOffered(SCOUTS, [force(soldiers(44), 44)])).toEqual([]);
  });

  /** A slider needs an end, and reaching the top rank must not bring it nearer. */
  it("stop at what the rank below may lead when the highest has no limit, however much is in the Command", () => {
    const ranks = toRanksInUse(officerRanks("Land", [44, 220, null]));

    expect(sizesOffered(soldiers(10), [], ranks).at(-1)).toBe(220);
    expect(sizesOffered(soldiers(10), [force(soldiers(10), 220)], ranks).at(-1)).toBe(220);
  });

  /** The organisation is the same each time, so only the design's domain can make the difference. */
  it("use the ranks of the domain the design moves in, and the lower limit in a mixed fleet", () => {
    const ranks = toRanksInUse([...officerRanks("Land", [44]), ...officerRanks("Water", [44, 220]), ...officerRanks("BelowWater", [60])]);

    expect(sizesOffered(soldiers(10), [], ranks, "Land").at(-1)).toBe(40);
    expect(sizesOffered(soldiers(10), [], ranks, "Water").at(-1)).toBe(220);
    expect(sizesOffered(soldiers(10), [force(soldiers(10), 30, "Water")], ranks, "BelowWater")).toEqual([10, 20, 30]);
  });
});

describe("toRanksInUse", () => {
  it.each([{ isUnlocked: false }, { inUse: false }])("leaves out a rank with %o, whatever order the ranks arrive in", (change) => {
    const [first, second, third] = officerRanks("Land", [44, 220, 1000]);
    const ranks = toRanksInUse([{ ...third, ...change }, second, first]);

    expect(troopLimitFor([{ movementDomain: "Land" }], ranks)).toBe(220);
  });
});
