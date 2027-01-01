import { toRanksInUse } from "../commandTroopLimit";
import { toCommissionedOrganisation, type CommissionedOrganisation, type ForceOrganisation } from "../forceOrganisation";
import {
  INITIAL_COLLAPSE_STATE,
  buildCommandTree as buildCommandTreeWithOfficers,
  buildForceNode,
  collapsibleLevels,
  isBranchCollapsed,
  summariseChildren,
  withBranchCollapsed,
  withLevelCollapsed,
  type HierarchyForce,
  type HierarchyNode,
} from "../hierarchyTree";
import { buildOfficerChain } from "../officerChain";
import { toUnlockedUnitTemplates } from "../unitTemplates";
import { officerRanks } from "./officerRankFixtures";
import { templateSummary } from "./unitTemplateFixtures";

const [SETTLER] = toUnlockedUnitTemplates([templateSummary(1, "Settler")]);
const INFANTRY: CommissionedOrganisation = {
  kind: "commissioned",
  tiers: [
    { name: "Company", namePlural: "Companies", multiplier: 10, size: 10 },
    { name: "Platoon", namePlural: "Platoons", multiplier: 5, size: 50 },
    { name: "Battalion", namePlural: "Battalions", multiplier: 2, size: 100 },
  ],
};
const SETTLERS: ForceOrganisation = { kind: "unled", baseSize: 25, defaultSize: 200, maximumSize: 200, countsTowardsCommandLimit: false };

function force(organisation: ForceOrganisation, troops: number): HierarchyForce {
  return { id: 1, template: SETTLER, organisation, troops };
}

/** Under one officer with no limit, so that every Force is whole and directly under the root. */
function buildCommandTree(unnumberedForces: readonly HierarchyForce[]) {
  const forces = unnumberedForces.map((unnumbered, index) => ({ ...unnumbered, id: index + 1 }));

  return buildCommandTreeWithOfficers(forces, buildOfficerChain(forces, toRanksInUse(officerRanks("Land", [null]))));
}

/** Staffs of 10 in Cohorts of 50, as loaded from the server with the given saved plurals. */
function savedOrganisation(staffPlural: string | null, cohortPlural: string | null): ForceOrganisation {
  return toCommissionedOrganisation({
    tagId: 1,
    tagCode: "infantry",
    tagDisplayName: "Infantry",
    movementDomain: "Land",
    maxTiers: 2,
    rankTitles: ["Lieutenant", "Captain"],
    rankMaxSoldiers: [null, null],
    isDefault: false,
    tiers: [
      { tierIndex: 1, name: "Staff", namePlural: staffPlural, multiplier: 10 },
      { tierIndex: 2, name: "Cohort", namePlural: cohortPlural, multiplier: 5 },
    ],
  });
}

/** A Unit as the split dialog shows it: its label, and the full size of each formation directly under it. */
function outline(node: HierarchyNode): [string, number[]] {
  return [node.label, node.children.map((child) => child.size)];
}

/** An organisation with this smallest formation, alone or under two larger tiers. */
function organisationOf(smallestFormation: number, hasSeveralTiers: boolean): ForceOrganisation {
  const multipliers = hasSeveralTiers ? [1, 5, 10] : [1];

  return {
    ...INFANTRY,
    tiers: multipliers.map((multiplier, index) => ({ name: `Tier ${index + 1}`, namePlural: `Tier ${index + 1}s`, multiplier, size: smallestFormation * multiplier })),
  };
}

function descendants(node: HierarchyNode): HierarchyNode[] {
  return node.children.flatMap((child) => [child, ...descendants(child)]);
}

describe("summariseChildren", () => {
  it("names and counts what is in the branch", () => {
    const [platoon] = buildCommandTree([force(INFANTRY, 50)]).children;

    expect(summariseChildren(platoon.children)).toMatchObject({ label: "5 Companies", troops: 50 });
  });

  it("uses the player's own plural, for whole Forces and the formations inside them alike", () => {
    const staves = savedOrganisation("Staves", "Cohortes");
    const { children } = buildCommandTree([force(staves, 50), force(staves, 50)]);

    expect(summariseChildren(children).label).toBe("2 Settler Cohortes");
    expect(summariseChildren(children[0].children).label).toBe("5 Staves");
  });

  it("falls back to the regular plural for a tier saved before plurals were stored", () => {
    const [cohort] = buildCommandTree([force(savedOrganisation(null, null), 50)]).children;

    expect(summariseChildren(cohort.children).label).toBe("5 Staffs");
  });

  /** "8 Settlers" would read as eight troops. */
  it("counts an unled unit in groups and forces, not troops", () => {
    const { children } = buildCommandTree([force(SETTLERS, 200), force(SETTLERS, 25)]);

    expect(summariseChildren(children[0].children).label).toBe("8 Settler groups");
    expect(summariseChildren(children).label).toBe("2 Settler forces");
  });

  it("gives each kind its own line when the branch is mixed", () => {
    const { children } = buildCommandTree([force(INFANTRY, 10), force(INFANTRY, 100), force(INFANTRY, 10)]);

    expect(summariseChildren(children)).toMatchObject({ label: "2 Settler Companies\n1 Settler Battalion", troops: 120 });
  });
});

describe("collapsibleLevels", () => {
  const battalionAndCompany = buildCommandTree([force(INFANTRY, 100), { ...force(INFANTRY, 10), id: 2 }]);

  it("finds a level for each row the deepest Force reaches", () => {
    expect(collapsibleLevels(battalionAndCompany, INITIAL_COLLAPSE_STATE).map(({ level }) => level)).toEqual([1, 2, 3]);
  });

  /** A lone Force has nothing to be gathered with, so its row gets no button, and the numbering of the rest does not shift. */
  it("leaves out a level with nothing to collapse", () => {
    expect(collapsibleLevels(buildCommandTree([force(INFANTRY, 50)]), INITIAL_COLLAPSE_STATE).map(({ level }) => level)).toEqual([2]);
  });

  it("counts a level as collapsed only once every branch to it is, and as hidden beneath a collapsed one", () => {
    const expanded = withLevelCollapsed(INITIAL_COLLAPSE_STATE, 3, false);
    const partly = collapsibleLevels(battalionAndCompany, withBranchCollapsed(expanded, "command/1/0", true));
    const beneath = collapsibleLevels(battalionAndCompany, withBranchCollapsed(expanded, "command/1", true));

    expect(partly.map(({ isCollapsed }) => isCollapsed)).toEqual([false, false, false]);
    expect(beneath.map(({ isCollapsed }) => isCollapsed)).toEqual([false, true, false]);
    expect(beneath.map(({ isHidden }) => isHidden)).toEqual([false, false, true]);
  });

  /** Without this the level's button would leave behind any branch the player had set by hand. */
  it("overrides branches set on their own when their level is set, leaving other levels' alone", () => {
    const byHand = withBranchCollapsed(withBranchCollapsed(INITIAL_COLLAPSE_STATE, "command/1/0", false), "command/1", true);
    const collapse = withLevelCollapsed(byHand, 3, true);

    const [battalion] = battalionAndCompany.children;

    expect(isBranchCollapsed(collapse, "command/1/0", battalion.children[0])).toBe(true);
    expect(isBranchCollapsed(collapse, "command/1", battalion)).toBe(true);
  });
});

describe("buildForceNode", () => {
  /** A Unit belongs to the smallest tier that can hold it, with full formations first and the remainder last. */
  it.each([
    { size: 10, expected: ["Settler Company", []] },
    { size: 30, expected: ["Settler Platoon", [10, 10, 10]] },
    { size: 60, expected: ["Settler Battalion", [50, 10]] },
    { size: 90, expected: ["Settler Battalion", [50, 40]] },
  ])("works out the formations of a Unit of $size", ({ size, expected }) => {
    expect(outline(buildForceNode(force(INFANTRY, size)))).toEqual(expected);
  });

  it("divides a formation under strength by the same rule", () => {
    const [, remainder] = buildForceNode(force(INFANTRY, 90)).children;

    expect(outline(remainder)).toEqual(["Platoon", [10, 10, 10, 10]]);
  });

  /** The same sizes as the server's UnitDivisionRulesTests, since the server refuses a cut it does not agree with. */
  describe.each([5, 10, 22, 44].flatMap((smallest) => [false, true].map((hasSeveralTiers) => ({ smallest, hasSeveralTiers }))))(
    "with a smallest formation of $smallest (several tiers: $hasSeveralTiers)",
    ({ smallest, hasSeveralTiers }) => {
      const organisation = organisationOf(smallest, hasSeveralTiers);

      it.each([1, 2, 4, 5, 9, 10, 11, 23])("divides a Unit of %i formations down to the smallest, and one more troop keeps it whole", (count) => {
        const node = buildForceNode(force(organisation, smallest * count));
        const smallestFormations = descendants(node).filter(({ children }) => children.length === 0);

        expect(smallestFormations.map(({ size }) => size)).toEqual(Array(count > 1 ? count : 0).fill(smallest));
        expect(buildForceNode(force(organisation, smallest * count + 1)).children).toEqual([]);
      });
    },
  );

  /** No tier's name fits it. */
  it("names a Unit above the largest formation after itself alone, with the largest formations first and the remainder last", () => {
    expect(outline(buildForceNode(force(INFANTRY, 230)))).toEqual(["Settler", [100, 100, 30]]);
  });

  it("keeps the shape of a Unit with losses, and shares the troops it has left between its formations", () => {
    const platoon = buildForceNode({ ...force(INFANTRY, 50), current: { troops: 40, injured: 5, initialStrength: 50 } });

    expect(platoon).toMatchObject({ troops: 40, health: { healthy: 35, injured: 5, initialStrength: 50 }, size: 50 });
    expect(platoon.children.map(({ troops, size, health }) => [troops, size, health])).toEqual(Array(5).fill([8, 10, undefined]));
  });

  it("puts what is left over from an unled Unit's base groups on the last of them", () => {
    expect(buildForceNode(force(SETTLERS, 160)).children.map((group) => group.size)).toEqual([25, 25, 25, 25, 25, 35]);
  });
});

describe("buildCommandTree", () => {
  it("branches each Force by the player's own multipliers, down to the smallest formation", () => {
    const [battalion] = buildCommandTree([force(INFANTRY, 100)]).children;

    expect(battalion.children.map((platoon) => platoon.troops)).toEqual([50, 50]);
    expect(battalion.children[0].children.map((company) => company.troops)).toEqual([10, 10, 10, 10, 10]);
    expect(battalion.children[0].children[0].children).toEqual([]);
  });

  describe.each([[10], [50], [90, 30], [100, 230, 10]])("with Units of %i, %i and %i", (...sizes) => {
    const LOST_PER_UNIT = 7;
    const soldiers = sizes
      .filter((size) => size != null)
      .map((size, index) => ({
        ...force(INFANTRY, size),
        id: index + 1,
        current: { troops: size - LOST_PER_UNIT, injured: 2, initialStrength: size },
      }));
    const settlers = { ...force(SETTLERS, 50), id: 99 };
    const forces = [settlers, ...soldiers];
    const officers = buildOfficerChain(forces, toRanksInUse(officerRanks("Land", [44, 220, 1000])));
    const tree = buildCommandTreeWithOfficers(forces, officers);
    const nodes = [tree, ...descendants(tree)];

    it("puts every officer above what they lead, and the settlers directly under the commander", () => {
      for (const { id, superiorId, led } of officers) {
        const node = nodes.find(({ officer }) => officer?.id === id)!;
        const juniors = officers.filter((junior) => junior.superiorId === id).map((junior) => junior.id);

        expect(node.children.flatMap(({ officer }) => officer?.id ?? [])).toEqual(juniors);
        expect(node.children.filter(({ forceId }) => forceId != null).map(({ forceId, size }) => ({ forceId, troops: size }))).toEqual(
          superiorId == null ? [...led, { forceId: 99, troops: 50 }] : led,
        );
      }
    });

    it("shares each Unit's losses and wounded between its officers, losing nobody", () => {
      for (const { id, current } of soldiers) {
        const shares = nodes.filter(({ forceId }) => forceId === id);

        expect(shares.reduce((total, { troops }) => total + troops, 0)).toBe(current.troops);
        expect(shares.reduce((total, { health }) => total + health!.injured, 0)).toBe(current.injured);
        expect(shares.every(({ isFixed }) => !isFixed)).toBe(true);
      }
    });
  });

  it("stands Forces side by side under nothing when nobody commands them", () => {
    const tree = buildCommandTreeWithOfficers([force(SETTLERS, 50), { ...force(SETTLERS, 25), id: 2 }], []);

    expect(tree).toMatchObject({ isHeadless: true, children: [{ forceId: 1 }, { forceId: 2 }] });
    expect(collapsibleLevels(tree, INITIAL_COLLAPSE_STATE).map(({ level }) => level)).not.toContain(1);
  });

  it("fixes the shares of a Unit that are not whole formations, which the server would refuse to cut", () => {
    const shares = [34, 16].map((troops, index) => ({
      id: index + 2,
      superiorId: 1,
      movementDomain: "Land" as const,
      level: 1,
      title: "Lieutenant",
      led: [{ forceId: 1, troops }],
    }));
    const tree = buildCommandTreeWithOfficers([force(INFANTRY, 50)], [{ ...shares[0], id: 1, superiorId: null, led: [] }, ...shares]);

    expect(descendants(tree).filter(({ forceId }) => forceId != null)).toMatchObject([
      { size: 34, isFixed: true, children: [] },
      { size: 16, isFixed: true, children: [] },
    ]);
  });
});
