import { toCommissionedOrganisation, type ForceOrganisation } from "../forceOrganisation";
import {
  INITIAL_COLLAPSE_STATE,
  buildCommandTree,
  buildForceNode,
  collapsibleLevels,
  isBranchCollapsed,
  summariseChildren,
  withBranchCollapsed,
  withLevelCollapsed,
  type HierarchyForce,
  type HierarchyNode,
} from "../hierarchyTree";
import { toUnlockedUnitTemplates } from "../unitTemplates";
import { templateSummary } from "./unitTemplateFixtures";

const [SETTLER] = toUnlockedUnitTemplates([templateSummary(1, "Settler")]);
const INFANTRY: ForceOrganisation = {
  kind: "commissioned",
  movementDomain: "Land",
  tiers: [
    { name: "Company", namePlural: "Companies", multiplier: 10, size: 10 },
    { name: "Platoon", namePlural: "Platoons", multiplier: 5, size: 50 },
    { name: "Battalion", namePlural: "Battalions", multiplier: 2, size: 100 },
  ],
  rankTitles: ["Lieutenant", "Captain", "Major", "Colonel"],
};
const SETTLERS: ForceOrganisation = { kind: "unled", baseSize: 25, defaultSize: 200, maximumSize: 200 };

function force(organisation: ForceOrganisation, troops: number): HierarchyForce {
  return { id: 1, template: SETTLER, organisation, troops };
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

function levels(node: HierarchyNode): (number | undefined)[] {
  return [node.rank?.level, ...(node.children.length > 0 ? levels(node.children[0]) : [])];
}

describe("summariseChildren", () => {
  it("names and counts what is in the branch, keeping their insignia when they are all alike", () => {
    const [platoon] = buildCommandTree([force(INFANTRY, 50)]).children;

    expect(summariseChildren(platoon.children)).toMatchObject({ label: "5 Companies", troops: 50, rank: { level: 1 } });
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

  /** No one insignia speaks for a mixture, so it shows none. */
  it("gives each kind its own line when the branch is mixed", () => {
    const { children } = buildCommandTree([force(INFANTRY, 10), force(INFANTRY, 100), force(INFANTRY, 10)]);

    expect(summariseChildren(children)).toMatchObject({ label: "2 Settler Companies\n1 Settler Battalion", troops: 120, rank: null });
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

    expect(isBranchCollapsed(collapse, "command/1/0")).toBe(true);
    expect(isBranchCollapsed(collapse, "command/1")).toBe(true);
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

  /** The Player has changed their tiers since it was recruited, so no formation can be cut from it. */
  it.each([55, 200])("shows a Unit of %i, which fits no tier, as a single card with nobody in command", (size) => {
    expect(buildForceNode(force(INFANTRY, size))).toMatchObject({ label: "Settler", rank: null, children: [] });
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

  /** Tier N is led by rank N, and the Command's own commander outranks them all. */
  it("puts the rank matching each tier in command, and one above the most senior over the whole", () => {
    const tree = buildCommandTree([force(INFANTRY, 10), force(INFANTRY, 100)]);

    expect(levels(tree.children[1])).toEqual([3, 2, 1]);
    expect(tree.rank).toEqual({ movementDomain: "Land", level: 4, title: "Colonel" });
    expect(tree.troops).toBe(110);
  });

  /** An unled Force has no officers at any level, so an insignia anywhere in it would invent one. */
  it("divides an unled Force into its base groups, with nobody in command", () => {
    const tree = buildCommandTree([force(SETTLERS, 75)]);

    expect(tree.children[0].children.map((group) => group.troops)).toEqual([25, 25, 25]);
    expect(levels(tree)).toEqual([undefined, undefined, undefined]);
  });
});
