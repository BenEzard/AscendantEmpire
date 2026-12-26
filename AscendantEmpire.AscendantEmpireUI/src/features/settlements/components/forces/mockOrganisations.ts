import type { ForceOrganisation, OrganisationTierSize } from "./forceOrganisation";

/** The default tiers and Land titles from MilitaryOrganisationDefaults, before the server trims them to the player's ranks. */
const DEMO_TIERS: readonly Omit<OrganisationTierSize, "size">[] = [
  { name: "Company", namePlural: "Companies", multiplier: 10 },
  { name: "Platoon", namePlural: "Platoons", multiplier: 5 },
  { name: "Battalion", namePlural: "Battalions", multiplier: 2 },
  { name: "Regiment", namePlural: "Regiments", multiplier: 5 },
  { name: "Division", namePlural: "Divisions", multiplier: 4 },
];
const DEMO_RANK_TITLES: readonly string[] = ["Lieutenant", "Captain", "Major", "Colonel", "Major General", "General"];
const DEMO_UNLED_SIZE_COUNT = 10;

/**
 * DEMO ONLY: gives every unit a range of sizes, whatever ranks the player has unlocked. Remove along with the mock unit templates.
 *
 * The player's own tiers are kept, with default ones added above them.
 */
export function loosenOrganisationForDemo(organisation: ForceOrganisation): ForceOrganisation {
  if (organisation.kind === "unled") {
    return { ...organisation, maximumSize: Math.max(organisation.maximumSize, organisation.baseSize * DEMO_UNLED_SIZE_COUNT) };
  }

  const tiers: OrganisationTierSize[] = [...organisation.tiers];

  for (const tier of DEMO_TIERS.slice(tiers.length)) {
    tiers.push({ ...tier, size: (tiers.at(-1)?.size ?? 1) * tier.multiplier });
  }

  return { ...organisation, tiers, rankTitles: [...organisation.rankTitles, ...DEMO_RANK_TITLES.slice(organisation.rankTitles.length)] };
}
