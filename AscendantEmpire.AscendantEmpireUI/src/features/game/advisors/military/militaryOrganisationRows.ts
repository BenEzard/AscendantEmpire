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
  /** Column 5 — tier 1: base soldiers; tiers above: fan-out of the tier below. May be blank while editing. */
  multiplier: CountValue;
}

/** The default tier names, smallest to largest. Doubles as the maximum tier count. */
const DEFAULT_TIER_NAMES = ["Company", "Platoon", "Battalion", "Regiment", "Division"] as const;

/** The maximum number of tiers a hierarchy may have (the absolute ceiling; a domain may cap it lower). */
export const MILITARY_ORGANISATION_ROW_COUNT = DEFAULT_TIER_NAMES.length;

/** The default name for a given tier, used to restore it when a row is re-ticked. */
export function defaultTierName(rowIndex: number): string {
  return DEFAULT_TIER_NAMES[rowIndex] ?? "";
}

/** A cleared, not-in-use tier — used when a row is unticked and for the rows the untick cascades into. */
export function makeClearedMilitaryOrganisationRow(): MilitaryOrganisationRow {
  return { inUse: false, name: "", multiplier: "" };
}
