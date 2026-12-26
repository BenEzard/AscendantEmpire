/**
 * A count field that may be temporarily empty while the user is editing.
 *
 * <remarks>
 * <para>
 * A blank (empty string) is a real value rather than a missing one. For the soldier ceiling it is the "no
 * ceiling" state of the top rank, which the server reports as null.
 * </para>
 * </remarks>
 */
export type CountValue = number | "";

/**
 * One row of the officer-class (rank) table.
 *
 * <remarks>
 * <para>
 * Officer ranks are now kept separate from organisation structure: a rank carries only its title and the
 * limits it imposes (soldier ceiling, specialist cap). The tier sizes live on the Organisation page. `Level`
 * is derived from the row position (row index + 1), so it isn't stored here.
 * </para>
 * <para>
 * The server owns which levels are unlocked and what each one's caps are; the player only chooses which of
 * their unlocked levels to use.
 * </para>
 * </remarks>
 */
export interface OfficerRow {
  /** Column 1 — whether this level is in use. */
  inUse: boolean;
  /** Column 6 — whether the player has unlocked this level; a locked level cannot be in use or edited. */
  isUnlocked: boolean;
  /** Technologies that would unlock this level, any one being enough. Null when the server hasn't said, as before loading. */
  unlockingTechnologyNames: string[] | null;
  /** Column 3 — the rank title (e.g. "General"). Always a string (never null). */
  title: string;
  /** Column 4 — the hard soldier ceiling. Blank means "no ceiling" (the top rank). */
  maxSoldiers: CountValue;
  /** Column 5 — the maximum number of attached specialists. */
  maxSpecialists: CountValue;
}

/** The fixed number of rows every officer-class table has; matches PlayerOfficerRank.MAX_LEVEL on the backend. */
export const OFFICER_ROW_COUNT = 6;

/** A locked, not-in-use placeholder row — what the table shows before the server's ranks have loaded. */
export function makeClearedOfficerRow(): OfficerRow {
  return { inUse: false, isUnlocked: false, unlockingTechnologyNames: null, title: "", maxSoldiers: "", maxSpecialists: "" };
}
