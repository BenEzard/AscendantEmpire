import type { Mock } from "vitest";

import type { ObservedForceTile } from "@/features/map/components/TileTypes";
import { templateSummary } from "@/features/settlements/components/forces/__tests__/unitTemplateFixtures";

export const INFANTRY_TEMPLATE_ID = 10;
export const SETTLER_TEMPLATE_ID = 20;

/** A unit of the player's own in the field. */
export function fieldUnit(overrides: Partial<ObservedForceTile>): ObservedForceTile {
  return {
    id: 1,
    recordType: 1,
    commandId: 100 + (overrides.id ?? 1),
    forceName: "Infantry Command",
    ownerPlayerId: 1,
    unitTemplateId: INFANTRY_TEMPLATE_ID,
    healthyTroops: 50,
    injuredTroops: 0,
    initialStrength: 50,
    hasCampaignMovementRemaining: true,
    campaignMovementRemaining: 2,
    campaignMovementPoints: 2,
    building: null,
    ...overrides,
  };
}

/** Infantry in Companies of 10 and Platoons of 50, and unled Settlers in groups of 25. */
export function mockOrganisations(api: { getPlayerTemplates: Mock; getOrganisationTags: Mock; getOrganisationStructure: Mock }) {
  api.getPlayerTemplates.mockResolvedValue([
    templateSummary(INFANTRY_TEMPLATE_ID, "Infantry"),
    templateSummary(SETTLER_TEMPLATE_ID, "Settler", { organisationTagCode: "settler" }),
  ]);

  api.getOrganisationTags.mockResolvedValue([
    { id: 1, code: "infantry", displayName: "Infantry", movementDomain: "Land", leadershipModel: "Commissioned", unledBaseSize: null, unledDefaultSize: null, unledMaxSize: null },
    { id: 2, code: "settler", displayName: "Settler", movementDomain: "Land", leadershipModel: "Unled", unledBaseSize: 25, unledDefaultSize: 200, unledMaxSize: 200 },
  ]);

  api.getOrganisationStructure.mockResolvedValue({
    tagId: 1,
    tagCode: "infantry",
    tagDisplayName: "Infantry",
    movementDomain: "Land",
    maxTiers: 2,
    rankTitles: ["Lieutenant", "Captain"],
    rankMaxSoldiers: [null, null],
    isDefault: true,
    tiers: [
      { tierIndex: 1, name: "Company", namePlural: "Companies", multiplier: 10 },
      { tierIndex: 2, name: "Platoon", namePlural: "Platoons", multiplier: 5 },
    ],
  });
}
