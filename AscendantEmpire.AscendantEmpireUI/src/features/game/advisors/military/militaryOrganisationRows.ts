import { pluralise } from "@/util/pluralise";

/**
 * A count field that may be temporarily empty while the user is editing (blank is coerced to 0 only in the
 * size calculation, so the maths never sees a NaN).
 */
export type CountValue = number | "";

/**
 * One tier of an organisation hierarchy.
 *
 * <remarks>
 * <para>
 * Organisation hierarchy is kept separate from officer rank. A tier carries a customisable name and a single
 * multiplier: for tier 1 it is the base number of soldiers; for tiers above it is the fan-out (how many of the
 * tier below group into one). `Level` (the positional rank) and the absolute soldier size are both derived, so
 * neither is stored here.
 * </para>
 * </remarks>
 */
export interface MilitaryOrganisationRow {
  /** Column 1 — whether this tier is in use. */
  inUse: boolean;
  /** Column 4 — the (cosmetic, customisable) tier name. Always a string (never null). */
  name: string;
  /** Column 5 — the plural of the tier name, customisable alongside it. */
  namePlural: string;
  /** Column 6 — tier 1: base troops; tiers above: fan-out of the tier below. May be blank while editing. */
  multiplier: CountValue;
}

/** The default tier names, smallest to largest. Doubles as the maximum tier count. */
const DEFAULT_TIER_NAMES = ["Company", "Platoon", "Battalion", "Regiment", "Division"] as const;

/** The maximum number of tiers a hierarchy may have (the absolute ceiling; a domain may cap it lower). */
export const MILITARY_ORGANISATION_ROW_COUNT = DEFAULT_TIER_NAMES.length;

/** The longest a tier name or plural may be; matches PlayerOrganisationStructureTier.NAME_MAX_LENGTH on the backend. */
export const TIER_NAME_MAX_LENGTH = 100;

/** The default name for a given tier, used to restore it when a row is re-ticked. */
export function defaultTierName(rowIndex: number): string {
  return DEFAULT_TIER_NAMES[rowIndex] ?? "";
}

/** The plural a tier name starts with, until the player types their own. */
export function defaultTierPlural(name: string): string {
  return name.trim() === "" ? "" : pluralise(name);
}

/** Coerces a possibly-empty count field to a number, treating blank as 0 for calculation purposes. */
function toCount(value: CountValue): number {
  return value === "" ? 0 : value;
}

/** The compounded troop count of every tier: tier 1 is its base, and each tier after it is its fan-out × the tier before (e.g. base 10, fan-out 5 → 50). */
export function computeSizes(rows: MilitaryOrganisationRow[]): number[] {
  const sizes: number[] = [];
  for (const { multiplier } of rows) {
    sizes.push(toCount(multiplier) * (sizes.at(-1) ?? 1));
  }
  return sizes;
}

/** Lists the tiers holding more troops than their rank can lead, or null when none do. */
export function describeOverLimitTiers(rows: MilitaryOrganisationRow[], rankMaxSoldiers: (number | null)[]): string | null {
  const descriptions = computeSizes(rows).flatMap((size, index) => {
    const maximum = rankMaxSoldiers[index];
    return maximum != null && size > maximum
      ? [`tier ${index + 1} has ${size.toLocaleString("en-US")} troops (maximum ${maximum.toLocaleString("en-US")})`]
      : [];
  });
  return descriptions.length === 0 ? null : descriptions.join(", ");
}

/** A cleared, not-in-use tier — used when a row is unticked and for the rows the untick cascades into. */
export function makeClearedMilitaryOrganisationRow(): MilitaryOrganisationRow {
  return { inUse: false, name: "", namePlural: "", multiplier: "" };
}
