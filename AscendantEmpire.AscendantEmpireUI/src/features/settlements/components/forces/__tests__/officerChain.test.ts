import { toRanksInUse } from "../commandTroopLimit";
import type { ForceOrganisation } from "../forceOrganisation";
import type { HierarchyForce } from "../hierarchyTree";
import { buildOfficerChain, canLeadTogether, type ChainOfficer } from "../officerChain";
import { toUnlockedUnitTemplates } from "../unitTemplates";
import { officerRanks } from "./officerRankFixtures";
import { templateSummary } from "./unitTemplateFixtures";

const LIMITS = [44, 220, 1000];
const RANKS = toRanksInUse(officerRanks("Land", LIMITS));
const [ARCHER_TEMPLATE, INFANTRY_TEMPLATE, SHIP_TEMPLATE, SUBMARINE_TEMPLATE] = toUnlockedUnitTemplates([
  templateSummary(1, "Infantry"),
  templateSummary(2, "Ship", { movementDomain: "Water" }),
  templateSummary(3, "Submarine", { movementDomain: "BelowWater" }),
  templateSummary(4, "Archer"),
]);
const SETTLERS: ForceOrganisation = { kind: "unled", baseSize: 25, defaultSize: 200, maximumSize: 200, countsTowardsCommandLimit: false };
const SCOUTS: ForceOrganisation = { kind: "unled", baseSize: 1, defaultSize: 1, maximumSize: 100, countsTowardsCommandLimit: true };

function soldiersIn(formation: number): ForceOrganisation {
  return { kind: "commissioned", tiers: [{ name: "Company", namePlural: "Companies", multiplier: formation, size: formation }] };
}

function force(id: number, troops: number, organisation = soldiersIn(1), template = INFANTRY_TEMPLATE): HierarchyForce {
  return { id, template, organisation, troops };
}

function countLed(officer: ChainOfficer, officers: readonly ChainOfficer[]): number {
  const direct = officer.led.reduce((total, { troops }) => total + troops, 0);

  return officers.filter(({ superiorId }) => superiorId === officer.id).reduce((total, junior) => total + countLed(junior, officers), direct);
}

describe("buildOfficerChain", () => {
  /** The same rules as the server's OfficerChainTests, since the dialog shows the officers before the server appoints them. */
  describe.each([1, 7, 10, 30, 44].flatMap((formation) => [1, 2, 9].map((formationsPerUnit) => ({ formation, formationsPerUnit }))))(
    "with Units of $formationsPerUnit formations of $formation",
    ({ formation, formationsPerUnit }) => {
      const organisation = soldiersIn(formation);
      // The two types take turns, so that Units of one type are never next to each other.
      const soldiers = [1, 2, 3, 4].map((id) => force(id, formation * formationsPerUnit, organisation, id % 2 === 0 ? ARCHER_TEMPLATE : INFANTRY_TEMPLATE));
      const typeOf = ({ led }: ChainOfficer) => led[0].forceId % 2;

      it.each([0, 40])("fills the lowest rank with whole formations of one Unit Type, under one commander who covers %i scouts as well", (scouts) => {
        const officers = buildOfficerChain([force(5, 200, SETTLERS), force(6, scouts, SCOUTS), ...soldiers], RANKS);
        const lowest = officers.filter(({ level }) => level === 1);
        const [commander, ...others] = officers;

        for (const { id, troops } of soldiers) {
          const led = officers.flatMap((officer) => officer.led).filter(({ forceId }) => forceId === id);
          expect(led.reduce((total, part) => total + part.troops, 0)).toBe(troops);
        }

        expect(lowest.flatMap(({ led }) => led).every(({ troops }) => troops % formation === 0)).toBe(true);
        expect(lowest.every((officer) => officer.led.every(({ forceId }) => forceId % 2 === typeOf(officer)))).toBe(true);
        expect(officers.flatMap(({ led }) => led).some(({ forceId }) => forceId > 4)).toBe(false);

        for (const type of [0, 1]) {
          const shares = lowest.filter((officer) => typeOf(officer) === type).map((officer) => countLed(officer, officers));
          expect(Math.max(...shares)).toBeLessThanOrEqual(LIMITS[0]);
          expect(shares.slice(0, -1).every((share) => share + formation > LIMITS[0])).toBe(true);
        }

        expect(commander.superiorId).toBeNull();
        expect(others.every(({ superiorId, level }) => level < officers.find(({ id }) => id === superiorId)!.level)).toBe(true);

        // Only a Command too large for every rank goes over a limit.
        if (countLed(commander, officers) + scouts <= LIMITS[LIMITS.length - 1]) {
          expect(countLed(commander, officers) + scouts).toBeLessThanOrEqual(LIMITS[commander.level - 1]);
        }

        expect(others.every((officer) => countLed(officer, officers) <= LIMITS[officer.level - 1])).toBe(true);
      });
    },
  );

  it("has nobody in command of unled Units alone", () => {
    expect(buildOfficerChain([force(1, 75, SETTLERS), force(2, 1, SCOUTS)], RANKS)).toEqual([]);
  });

  it("takes its officers from the domain the designs move in, and from the ships when submarines join them", () => {
    const ranks = toRanksInUse([...officerRanks("Land", LIMITS), ...officerRanks("Water", [10, null]), ...officerRanks("BelowWater", [30])]);
    const submarine = force(1, 20, soldiersIn(1), SUBMARINE_TEMPLATE);

    expect(buildOfficerChain([submarine], ranks)).toMatchObject([{ movementDomain: "BelowWater", level: 1 }]);
    expect(buildOfficerChain([submarine, force(2, 5, soldiersIn(1), SHIP_TEMPLATE)], ranks)[0]).toMatchObject({ movementDomain: "Water", level: 2 });
  });
});

describe("canLeadTogether", () => {
  const infantry = force(1, 10);

  it.each<[string, HierarchyForce, boolean]>([
    ["another Unit of the same type", force(2, 10), true],
    ["a second type", force(2, 10, soldiersIn(1), ARCHER_TEMPLATE), false],
    ["a type that needs no officer", force(2, 10, SCOUTS, ARCHER_TEMPLATE), true],
  ])("lets the lowest rank alone lead %s only when it is led by one officer", (_name, other, isAllowed) => {
    expect(canLeadTogether([infantry, other], toRanksInUse(officerRanks("Land", LIMITS.slice(0, 1))))).toBe(isAllowed);
    expect(canLeadTogether([infantry, other], RANKS)).toBe(true);
  });
});
