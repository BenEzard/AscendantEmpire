import type {
  CatalogueExtractionEfficiencyGrant,
  CatalogueGrant,
  CatalogueSustenanceModifierGrant,
  CatalogueTechnology,
  TechnologyGrantTargetType,
} from "../api/technologyApi";

// What a technology grants, said in words, and the square that stands for it on the node box.
//
// Pure — no React and no DOM, following technologyTreeLayout and technologyTreeGraph. The node's tooltip, the legend's key and the details panel's two
// modifier sections all read from here, which is the point: a grant has one wording, and repricing one cannot leave the canvas and the panel disagreeing.
//
// The badge list covers the authored grant kinds. Asset and unit-component unlocks will arrive as TechnologyGrant rows, which the target-grant path already
// covers, so a new kind only needs a GRANT_BADGE_KINDS entry.

/** Which sort of grant a square stands for. Unlocking and retiring are separate kinds because they are opposites, not two shades of one thing. */
export type GrantBadgeKind = "unlock" | "obsolete" | "sustenance" | "extraction";

/** One square's worth of grant: what it is, what it says, and a key unique within its technology. */
export interface GrantBadge {
  key: string;
  kind: GrantBadgeKind;
  label: string;
}

/**
 * How each kind is drawn and named.
 *
 * Every kind carries a letter as well as a colour. Nothing in this viewer is told apart by hue alone — the node's states differ in stroke weight and the
 * edges in dash pattern — and a 12px square is the last place to start.
 *
 * The unlock and obsolete tints match what the details panel already uses for the same two effects.
 */
export const GRANT_BADGE_KINDS: Record<GrantBadgeKind, { letter: string; rectClass: string; textClass: string; description: string }> = {
  unlock: { letter: "U", rectClass: "fill-emerald-100 stroke-emerald-500", textClass: "fill-emerald-800", description: "Unlocks something" },
  obsolete: { letter: "O", rectClass: "fill-amber-100 stroke-amber-500", textClass: "fill-amber-900", description: "Retires something" },
  sustenance: { letter: "S", rectClass: "fill-violet-100 stroke-violet-500", textClass: "fill-violet-800", description: "Sustenance modifier" },
  extraction: { letter: "E", rectClass: "fill-cyan-100 stroke-cyan-500", textClass: "fill-cyan-800", description: "Extraction efficiency" },
};

/** How big a square is, how round its corners are, and the class its letter takes — shared, so the legend's sample cannot drift from what the node draws. */
export const GRANT_BADGE_SIZE = 12;
export const GRANT_BADGE_CORNER_RADIUS = 2;
export const GRANT_BADGE_LETTER_CLASS = "text-[8px] font-bold";

/** Prose for each target type, since the enum member name is not a phrase a tooltip can sit in. */
const TARGET_TYPE_LABELS: Record<TechnologyGrantTargetType, string> = {
  Asset: "Asset",
  AssetMetaCategory: "Asset meta-category",
  UnitComponent: "Unit component",
  UnitTemplate: "Unit template",
  MapResourceType: "Map resource type",
};

/** The scale both ScaledPercent and ScaledAmount use on the server: 1,000 is 100%, and 1,000 is one unit. */
const SCALE = 1000;

/** What to divide a raw value by to read it. Derived from the scale rather than written out, so neither can be "corrected" into disagreeing with it. */
const PERCENT_DIVISOR = SCALE / 100;
const AMOUNT_DIVISOR = SCALE;

/** Said instead of a figure when a grant carries neither a flat nor a percent part — which a check constraint forbids, so seeing it means the row is damaged. */
const NO_VALUE = "grant has no value";

/**
 * A scaled value as a signed figure, with no trailing zeros.
 *
 * Rounded to three decimal places before trimming, so dividing cannot leave float noise in a label (0.07 × 100 = 7.000000000000001 is the shape to guard
 * against). Three places is lossless here: the percent divisor leaves at most one, the amount divisor at most three.
 */
function formatSigned(raw: number, divisor: number): string {
  const value = Math.round((raw / divisor) * 1000) / 1000;
  const sign = value < 0 ? "-" : "+";

  return `${sign}${Math.abs(value)}`;
}

/** What a technology unlocks or retires. */
export function describeTargetGrant(grant: CatalogueGrant): string {
  const verb = grant.grantEffect === "Unlock" ? "Unlocks" : "Retires";
  const targetType = TARGET_TYPE_LABELS[grant.targetType];

  // A grant carries no foreign key, so it outlives what it points at. Naming the gap beats a tooltip reading "Unlocks Asset — null".
  if (grant.targetDisplayName === null) {
    return `${verb} ${targetType} #${grant.targetId} — target no longer exists`;
  }

  return `${verb} ${targetType} — ${grant.targetDisplayName}`;
}

/** What a technology does to a sustenance value, in which biome. */
export function describeSustenanceModifierGrant(grant: CatalogueSustenanceModifierGrant): string {
  const parts: string[] = [];

  if (grant.flatValue !== 0) {
    parts.push(formatSigned(grant.flatValue, AMOUNT_DIVISOR));
  }

  if (grant.percentValue !== 0) {
    parts.push(`${formatSigned(grant.percentValue, PERCENT_DIVISOR)}%`);
  }

  // The biome's enum member name, which is what the server sends and what the biome catalogue happens to name it. Resolving it through the biome read would
  // cost this module its purity for a difference that does not exist today.
  const where = grant.biomeTypeId === null ? "every biome" : grant.biomeTypeId;

  if (parts.length === 0) {
    return `${grant.resource} in ${where} — ${NO_VALUE}`;
  }

  return `${grant.resource} ${parts.join(" and ")} in ${where}`;
}

/** What a technology does to an Asset's extraction efficiency. */
export function describeExtractionEfficiencyGrant(grant: CatalogueExtractionEfficiencyGrant): string {
  const parts: string[] = [];

  if (grant.flatValue !== 0) {
    parts.push(`${formatSigned(grant.flatValue, PERCENT_DIVISOR)}%`);
  }

  // Marked as a share of the base, because the flat part above is percentage points added outright and the two would otherwise read identically.
  if (grant.percentValue !== 0) {
    parts.push(`${formatSigned(grant.percentValue, PERCENT_DIVISOR)}% of base`);
  }

  if (parts.length === 0) {
    return `${grant.assetDisplayName} extraction — ${NO_VALUE}`;
  }

  return `${grant.assetDisplayName} extraction ${parts.join(" and ")}`;
}

/**
 * Every technology's grants as badges, keyed by technology id.
 *
 * A technology that grants nothing is absent rather than present with an empty array, so a lookup miss and "grants nothing" are the same answer.
 *
 * Built once per catalogue and memoised by the viewer. The map is as referentially stable as the catalogue it came from, which is what lets it cross the
 * node layer's memo boundary without re-rendering a couple of hundred boxes on every pan frame.
 */
export function buildTechnologyGrantBadges(technologies: readonly CatalogueTechnology[]): ReadonlyMap<number, GrantBadge[]> {
  const badgesById = new Map<number, GrantBadge[]>();

  for (const technology of technologies) {
    const badges: GrantBadge[] = [
      ...technology.grants.map((grant) => ({
        key: `${grant.grantEffect}-${grant.targetType}-${grant.targetId}`,
        kind: (grant.grantEffect === "Unlock" ? "unlock" : "obsolete") as GrantBadgeKind,
        label: describeTargetGrant(grant),
      })),
      ...technology.sustenanceModifierGrants.map((grant) => ({
        key: `sustenance-${grant.resource}-${grant.biomeTypeId ?? "all"}`,
        kind: "sustenance" as GrantBadgeKind,
        label: describeSustenanceModifierGrant(grant),
      })),
      ...technology.extractionEfficiencyGrants.map((grant) => ({
        key: `extraction-${grant.assetId}`,
        kind: "extraction" as GrantBadgeKind,
        label: describeExtractionEfficiencyGrant(grant),
      })),
    ];

    if (badges.length > 0) {
      badgesById.set(technology.id, badges);
    }
  }

  return badgesById;
}
