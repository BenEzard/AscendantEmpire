import { DOMAIN_TYPE_LABELS } from "@/components/game/domainLabels";
import type { TechnologyGrantEffect, TechnologyGrantTargetType, TileResource } from "@/features/entitysetuptool/api/technologyApi";
import type { DomainType } from "@/features/unitdesign/types/UnitComponent";
import { TILE_RESOURCE_LABELS } from "./tileResourceLabels";

// What a technology grants, said in words, and the square that stands for it.
//
// Pure — no React and no DOM. The tree node's tooltip, the tree legend's key, the Entity Setup Tool's details panel and the Science Advisor's research cards
// all read from here, which is the point: a grant has one wording, and repricing one cannot leave the canvas, the panel and the game disagreeing.
//
// Lives in util rather than under a feature because more than one feature consumes it. The input shapes below are structural minimums rather than either
// feature's concrete grant types, so neither feature owns the contract; the enums are imported because an exhaustive target-type table and a checked grant
// effect are worth one import, and the domain label table because a rank grant's wording is the one place a domain is named.
//
// The badge list covers the authored grant kinds. Asset and unit-component unlocks will arrive as TechnologyGrant rows, which the target-grant path already
// covers, so a new kind only needs a GRANT_BADGE_KINDS entry.

/** Which sort of grant a square stands for. Unlocking and retiring are separate kinds because they are opposites, not two shades of one thing. */
export type GrantBadgeKind = "unlock" | "obsolete" | "yield" | "rank";

/** One square's worth of grant: what it is, what it says, and a key unique within its technology. */
export interface GrantBadge {
  key: string;
  kind: GrantBadgeKind;
  label: string;
}

/** What a target grant has to carry to be described. The catalogue's and the research read's grant rows both satisfy it. */
export interface TargetGrantLike {
  targetType: TechnologyGrantTargetType;
  targetId: number;
  targetDisplayName: string | null;
  grantEffect: TechnologyGrantEffect;
}

/** What a yield modifier grant has to carry. The biome is named rather than typed, since only its word is used. */
export interface YieldModifierGrantLike {
  resource: TileResource;
  biomeTypeId: string | null;
  flatValue: number;
  percentValue: number;
}

/** What a bonus to a MapResource's harvest has to carry. The terrain is named rather than typed, since only its words are used. */
export interface MapResourceYieldGrantLike {
  mapResourceTypeId: number;
  mapResourceTypeDisplayName: string;
  biomeTypeId: string | null;
  campaignMapGeographyTypeId: string | null;
  maximumBonus: number;
}

/** What an officer rank grant has to carry. The domain and level only, since a rank title is per-Player and a badge is the same for everyone. */
export interface OfficerRankGrantLike {
  movementDomain: DomainType;
  level: number;
}

/** A technology's grant collections — everything the badge list is composed from, and nothing else. */
export interface GrantedTechnologyLike {
  grants: readonly TargetGrantLike[];
  yieldModifierGrants: readonly YieldModifierGrantLike[];
  mapResourceYieldGrants: readonly MapResourceYieldGrantLike[];
  officerRankGrants: readonly OfficerRankGrantLike[];
}

/**
 * How each kind is drawn and named.
 *
 * Every kind carries a letter as well as a colour. Nothing in the tree viewer is told apart by hue alone — the node's states differ in stroke weight and the
 * edges in dash pattern — and a small square is the last place to start.
 *
 * The unlock and obsolete tints match what the details panel already uses for the same two effects. The letter is where an icon per kind will go.
 */
export const GRANT_BADGE_KINDS: Record<GrantBadgeKind, { letter: string; rectClass: string; textClass: string; description: string }> = {
  unlock: { letter: "U", rectClass: "fill-emerald-100 stroke-emerald-500", textClass: "fill-emerald-800", description: "Unlocks something" },
  obsolete: { letter: "O", rectClass: "fill-amber-100 stroke-amber-500", textClass: "fill-amber-900", description: "Retires something" },
  yield: { letter: "Y", rectClass: "fill-violet-100 stroke-violet-500", textClass: "fill-violet-800", description: "Yield modifier" },
  rank: { letter: "R", rectClass: "fill-rose-100 stroke-rose-500", textClass: "fill-rose-800", description: "Unlocks an officer rank" },
};

/** The size the tree's node boxes and its legend draw at, tuned to a 176px box and the research-bucket dots beside it. A research card draws larger. */
export const GRANT_BADGE_SIZE = 12;
export const GRANT_BADGE_CORNER_RADIUS = 2;

/**
 * The letter's class — weight only, no size.
 *
 * Tailwind v4 emits a utility only for a class string it finds literally in the source, so a computed `text-[Npx]` would never be generated and the letter
 * would silently render at the browser default. The size therefore travels as a number through {@link grantBadgeFontSize} and goes on as an inline style
 * instead.
 */
export const GRANT_BADGE_LETTER_CLASS = "font-bold";

/** The letter's font size for a square of the given size, as a number for an inline style. Two thirds, which is the 8px the tree has always drawn at 12px. */
export function grantBadgeFontSize(size: number): number {
  return Math.round(size * (2 / 3));
}

/** Prose for each target type, since the enum member name is not a phrase a sentence can sit in. Only reached for a target whose name has gone. */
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

/**
 * What a technology unlocks or retires.
 *
 * The target type is left out of the ordinary sentence: a player has no use for "Asset" or "Asset meta-category", and the one reader that wants it — the
 * Entity Setup Tool's details panel — already shows it in a column of its own.
 */
export function describeTargetGrant(grant: TargetGrantLike): string {
  const verb = grant.grantEffect === "Unlock" ? "Unlocks" : "Retires";

  // A grant carries no foreign key, so it outlives what it points at. The type stays here because with no name resolved it is all that identifies the target.
  if (grant.targetDisplayName === null) {
    return `${verb} ${TARGET_TYPE_LABELS[grant.targetType]} #${grant.targetId} — target no longer exists`;
  }

  return `${verb} ${grant.targetDisplayName}`;
}

/** What a technology does to a tile yield — a food or a material — in which biome. */
export function describeYieldModifierGrant(grant: YieldModifierGrantLike): string {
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
  const resource = TILE_RESOURCE_LABELS[grant.resource];

  if (parts.length === 0) {
    return `${resource} in ${where} — ${NO_VALUE}`;
  }

  return `${resource} ${parts.join(" and ")} in ${where}`;
}

/** What a technology can add to the harvest of a MapResource. "Up to", because each Round rolls how much of it the player gets. */
export function describeMapResourceYieldGrant(grant: MapResourceYieldGrantLike): string {
  const biome = grant.biomeTypeId === null ? "" : ` in ${grant.biomeTypeId}`;
  const geography = grant.campaignMapGeographyTypeId === null ? "" : ` on ${grant.campaignMapGeographyTypeId} tiles`;

  return `${grant.mapResourceTypeDisplayName} up to ${formatSigned(grant.maximumBonus, PERCENT_DIVISOR)}%${biome}${geography}`;
}

/** Tells one technology's bonuses to a MapResource's harvest apart. */
export function mapResourceYieldGrantKey(grant: MapResourceYieldGrantLike): string {
  return `map-resource-yield-${grant.mapResourceTypeId}-${grant.biomeTypeId ?? "all"}-${grant.campaignMapGeographyTypeId ?? "all"}`;
}

/** Which rank level on which domain's ladder a technology unlocks. Never a rank title, which a Player can rename. */
export function describeOfficerRankGrant(grant: OfficerRankGrantLike): string {
  return `Unlocks ${DOMAIN_TYPE_LABELS[grant.movementDomain]} rank level ${grant.level}`;
}

/**
 * One technology's grants as badges.
 *
 * Returns an empty list for a technology that grants nothing, where {@link buildTechnologyGrantBadges} omits it from its map instead — a card asks
 * about the technology in front of it, while the canvas asks a map whose misses mean the same as "grants nothing".
 */
export function technologyGrantBadges(technology: GrantedTechnologyLike): GrantBadge[] {
  return [
    ...technology.grants.map((grant) => ({
      key: `${grant.grantEffect}-${grant.targetType}-${grant.targetId}`,
      kind: (grant.grantEffect === "Unlock" ? "unlock" : "obsolete") as GrantBadgeKind,
      label: describeTargetGrant(grant),
    })),
    ...technology.yieldModifierGrants.map((grant) => ({
      key: `yield-${grant.resource}-${grant.biomeTypeId ?? "all"}`,
      kind: "yield" as GrantBadgeKind,
      label: describeYieldModifierGrant(grant),
    })),
    ...technology.mapResourceYieldGrants.map((grant) => ({
      key: mapResourceYieldGrantKey(grant),
      kind: "yield" as GrantBadgeKind,
      label: describeMapResourceYieldGrant(grant),
    })),
    ...technology.officerRankGrants.map((grant) => ({
      key: `rank-${grant.movementDomain}-${grant.level}`,
      kind: "rank" as GrantBadgeKind,
      label: describeOfficerRankGrant(grant),
    })),
  ];
}

/**
 * Every technology's grants as badges, keyed by technology id.
 *
 * A technology that grants nothing is absent rather than present with an empty array, so a lookup miss and "grants nothing" are the same answer.
 *
 * Built once per catalogue and memoised by the viewer. The map is as referentially stable as the catalogue it came from, which is what lets it cross the
 * node layer's memo boundary without re-rendering a couple of hundred boxes on every pan frame.
 */
export function buildTechnologyGrantBadges(technologies: readonly (GrantedTechnologyLike & { id: number })[]): ReadonlyMap<number, GrantBadge[]> {
  const badgesById = new Map<number, GrantBadge[]>();

  for (const technology of technologies) {
    const badges = technologyGrantBadges(technology);

    if (badges.length > 0) {
      badgesById.set(technology.id, badges);
    }
  }

  return badgesById;
}
