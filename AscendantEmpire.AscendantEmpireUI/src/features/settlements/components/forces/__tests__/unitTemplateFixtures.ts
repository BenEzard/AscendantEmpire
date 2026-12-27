import type { TemplateStats, TemplateSummary } from "@/features/unitdesign/api/templatesApi";
import { createEmptyDamageProfile } from "@/features/unitdesign/types/UnitComponent";

/** A template as the server sends it: a Land infantry unit unless its stats say otherwise. */
export function templateSummary(id: number, displayName: string, stats: Partial<TemplateStats> = {}): TemplateSummary {
  return {
    id,
    code: displayName.toLowerCase(),
    displayName,
    description: null,
    mapImagePath: "man-with-club_40px.png",
    isCustom: false,
    hasBeenPrototyped: false,
    bodyComponentId: 1,
    bodyComponentCode: "human",
    bodyComponentDisplayName: "Human",
    components: [],
    stats: {
      movementDomain: "Land",
      organisationTagCode: "infantry",
      hitpoints: 1000,
      power: 1000,
      campaignMovementPoints: 1000,
      battlefieldMovementPoints: 1000,
      totalSight: 1000,
      totalDetection: 1000,
      totalVisibility: 1000,
      totalWeight: 1000,
      carryingCapacity: 1000,
      attack: createEmptyDamageProfile(),
      resistance: createEmptyDamageProfile(),
      ...stats,
    },
  };
}
