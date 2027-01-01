import type { OrganisationStructure, OrganisationTag } from "@/features/game/advisors/military/militaryApi";

import { defaultForceSize, legalForceSizes, toCommissionedOrganisation, toUnledOrganisation, type CommissionedOrganisation } from "../forceOrganisation";

const STRUCTURE: OrganisationStructure = {
  tagId: 1,
  tagCode: "infantry",
  tagDisplayName: "Infantry",
  movementDomain: "Land",
  maxTiers: 3,
  rankTitles: ["Lieutenant", "Captain", "Major"],
  rankMaxSoldiers: [null, null, null],
  isDefault: false,
  tiers: [
    { tierIndex: 3, name: "Battalion", namePlural: "Battalions", multiplier: 2 },
    { tierIndex: 1, name: "Company", namePlural: "Companies", multiplier: 10 },
    { tierIndex: 2, name: "Platoon", namePlural: "Platoons", multiplier: 5 },
  ],
};
const SETTLERS: OrganisationTag = {
  id: 2,
  code: "settler",
  displayName: "Settler",
  movementDomain: "Land",
  leadershipModel: "Unled",
  unledBaseSize: 25,
  unledDefaultSize: 50,
  unledMaxSize: 110,
  countsTowardsCommandLimit: false,
};

function tierSizes({ tiers }: CommissionedOrganisation) {
  return tiers.map(({ size }) => size);
}

describe("a commissioned organisation", () => {
  /** Each tier multiplies the one below it, so taking them out of order would size every one wrongly. */
  it("sizes its tiers whatever order they arrive in, and offers the smallest first", () => {
    const organisation = toCommissionedOrganisation(STRUCTURE);

    expect(tierSizes(organisation)).toEqual([10, 50, 100]);
    expect(defaultForceSize(organisation)).toBe(10);
  });

  /** A tier with no officer rank unlocked to lead it cannot be fielded, though the player may still have it saved. */
  it("leaves out tiers past those the player's ranks can lead", () => {
    expect(tierSizes(toCommissionedOrganisation({ ...STRUCTURE, maxTiers: 2 }))).toEqual([10, 50]);
  });

  it("leaves out a tier larger than its officer can lead, and every tier above it", () => {
    expect(tierSizes(toCommissionedOrganisation({ ...STRUCTURE, rankMaxSoldiers: [44, 49, null] }))).toEqual([10]);
  });

  /** The server refuses every size of such a Unit, even when a higher rank could lead it. */
  it("has no legal size when its smallest formation is larger than its officer can lead", () => {
    expect(legalForceSizes(toCommissionedOrganisation({ ...STRUCTURE, rankMaxSoldiers: [9, null, null] }), 1000)).toEqual([]);
  });
});

describe("an unled organisation", () => {
  it("allows any whole number of base groups up to its maximum, and offers its own default", () => {
    const organisation = toUnledOrganisation(SETTLERS);

    expect(legalForceSizes(organisation, Infinity)).toEqual([25, 50, 75, 100]);
    expect(defaultForceSize(organisation)).toBe(50);
  });
});
