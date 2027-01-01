import { toRanksInUse } from "../commandTroopLimit";
import type { ForceOrganisation } from "../forceOrganisation";
import type { HierarchyForce } from "../hierarchyTree";
import { buildOfficerChain, toOfficerLines, type ChainOfficer } from "../officerChain";
import { toUnlockedUnitTemplates } from "../unitTemplates";
import { officerRanks } from "./officerRankFixtures";
import { templateSummary } from "./unitTemplateFixtures";

const LIMITS = [44, 220, 1000];
const RANKS = toRanksInUse(officerRanks("Land", LIMITS));
const [INFANTRY_TEMPLATE, SHIP_TEMPLATE, SUBMARINE_TEMPLATE] = toUnlockedUnitTemplates([
  templateSummary(1, "Infantry"),
  templateSummary(2, "Ship", { movementDomain: "Water" }),
  templateSummary(3, "Submarine", { movementDomain: "BelowWater" }),
]);
const SOLDIERS: ForceOrganisation = { kind: "commissioned", tiers: [] };
const SETTLERS: ForceOrganisation = { kind: "unled", baseSize: 25, defaultSize: 200, maximumSize: 200, countsTowardsCommandLimit: false };
const SCOUTS: ForceOrganisation = { kind: "unled", baseSize: 1, defaultSize: 1, maximumSize: 10, countsTowardsCommandLimit: true };

function force(id: number, troops: number, organisation = SOLDIERS, template = INFANTRY_TEMPLATE): HierarchyForce {
  return { id, template, organisation, troops };
}

function countLed(officer: ChainOfficer, officers: readonly ChainOfficer[]): number {
  const direct = officer.led.reduce((total, { troops }) => total + troops, 0);

  return officers.filter(({ superiorId }) => superiorId === officer.id).reduce((total, junior) => total + countLed(junior, officers), direct);
}

describe("buildOfficerChain", () => {
  /** The last is over every limit, as when the player stops using a rank. */
  it.each([1, 43, 44, 45, 88, 89, 219, 220, 221, 500, 1000, 1001])("gives every officer over %i troops the fewest juniors who can lead them", (troops) => {
    const officers = buildOfficerChain([force(1, troops)], RANKS);
    const lowestCovering = LIMITS.findIndex((limit) => troops <= limit) + 1;

    expect(officers[0]).toMatchObject({ superiorId: null, level: lowestCovering === 0 ? LIMITS.length : lowestCovering });
    expect(countLed(officers[0], officers)).toBe(troops);

    for (const officer of officers) {
      const juniors = officers.filter(({ superiorId }) => superiorId === officer.id);
      const led = countLed(officer, officers);
      const juniorLimit = LIMITS[officer.level - 2] ?? Infinity;

      expect(juniors).toHaveLength(led > juniorLimit ? Math.ceil(led / juniorLimit) : 0);
      expect(juniors.every(({ level }) => level === officer.level - 1)).toBe(true);
    }
  });

  it.each([44, 45, 221, 500])("gives %i troops the same officers however they are divided, scouts included, and nobody to lead the settlers", (troops) => {
    const whole = buildOfficerChain([force(1, troops)], RANKS);
    const divided = buildOfficerChain([force(1, 200, SETTLERS), force(2, troops - 14), force(3, 10), force(4, 4, SCOUTS)], RANKS);

    expect(divided.map(({ level, superiorId }) => ({ level, superiorId }))).toEqual(whole.map(({ level, superiorId }) => ({ level, superiorId })));
    expect(divided.flatMap(({ led }) => led).some(({ forceId }) => forceId === 1)).toBe(false);
  });

  it("has nobody in command of unled Units alone", () => {
    expect(buildOfficerChain([force(1, 75, SETTLERS), force(2, 1, SCOUTS)], RANKS)).toEqual([]);
  });

  it("takes its officers from the domain the designs move in, and from the ships when submarines join them", () => {
    const ranks = toRanksInUse([...officerRanks("Land", LIMITS), ...officerRanks("Water", [10, null]), ...officerRanks("BelowWater", [30])]);
    const submarine = force(1, 20, SOLDIERS, SUBMARINE_TEMPLATE);

    expect(buildOfficerChain([submarine], ranks)).toMatchObject([{ movementDomain: "BelowWater", level: 1 }]);
    expect(buildOfficerChain([submarine, force(2, 5, SOLDIERS, SHIP_TEMPLATE)], ranks)[0]).toMatchObject({ movementDomain: "Water", level: 2 });
  });
});

describe("toOfficerLines", () => {
  it("counts the officers of each rank, most senior first, and says what each leads once for those alike", () => {
    const forces = [force(1, 80), force(2, 41)];

    expect(toOfficerLines(buildOfficerChain(forces, RANKS), forces)).toMatchObject([
      { title: "Captain", count: 1, tooltip: "Leads 3 Lieutenants" },
      { title: "Lieutenant", count: 3, tooltip: "Leads 41 Infantry\n2 each lead 40 Infantry" },
    ]);
  });
});
