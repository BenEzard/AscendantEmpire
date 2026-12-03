import { FaLock } from "react-icons/fa6";

import { rankIcon, rankIconColourClass } from "@/components/game/rankIcons";
import type { DomainType } from "@/features/unitdesign/types/UnitComponent";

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
  /** Column 3 — the rank title (e.g. "General"). Always a string (never null). */
  title: string;
  /** Column 4 — the hard soldier ceiling. Blank means "no ceiling" (the top rank). */
  maxSoldiers: CountValue;
  /** Column 5 — the maximum number of attached specialists. */
  maxSpecialists: CountValue;
}

/** The fixed number of rows every officer-class table has; matches PlayerOfficerRank.MAX_LEVEL on the backend. */
export const OFFICER_ROW_COUNT = 6;

/** The bottom level can never be turned off, because an in-use set with nothing in it is refused. */
const BOTTOM_LEVEL = 1;

/** A locked, not-in-use placeholder row — what the table shows before the server's ranks have loaded. */
export function makeClearedOfficerRow(): OfficerRow {
  return { inUse: false, isUnlocked: false, title: "", maxSoldiers: "", maxSpecialists: "" };
}

interface OfficerClassTableProps {
  /** The rows to render (one per rank level). */
  rows: OfficerRow[];
  /** The domain this ladder belongs to, used to pick each level's static rank insignia. */
  movementDomain: DomainType;
  /** Called with a row index and a partial patch when an editable cell in that row changes. */
  onChangeRow: (rowIndex: number, patch: Partial<OfficerRow>) => void;
  /** Called when a row's In Use checkbox is toggled; the page owns the cascade behaviour. */
  onToggleInUse: (rowIndex: number, inUse: boolean) => void;
}

/** Fixed-width class for the Rank title field so it fills its column without stretching the whole row. */
const rankInputClass = "w-52 rounded border border-slate-300 px-2 py-0.5 text-sm";

/** Shared class for read-only cell values, rendered as muted plain text. */
const readonlyClass = "text-sm text-slate-500";

/** Formats a count with thousands separators for display. */
function formatGrouped(value: CountValue): string {
  return value === "" ? "—" : value.toLocaleString("en-US");
}

/**
 * The officer-class (rank) table shown under each domain.
 *
 * <remarks>
 * <para>
 * Every level is always shown, so the player can see what is still locked. A locked level shows a padlock in
 * the trailing lock column and its title as text, with a disabled In Use checkbox; an unlocked level keeps an
 * editable title and leaves that column empty. The caps are read-only for every level. Level 1 is never
 * offered for unticking, since the in-use levels must stay a non-empty run starting at it.
 * </para>
 * </remarks>
 */
export default function OfficerClassTable({ rows, movementDomain, onChangeRow, onToggleInUse }: OfficerClassTableProps) {
  return (
    <div className="rounded-md border border-slate-200">
      <table className="w-full text-sm">
        <thead>
          <tr className="border-b border-slate-200 text-left text-xs text-slate-500">
            <th className="w-20 whitespace-nowrap px-2 py-0.5 text-center font-medium">In Use</th>
            <th className="w-20 whitespace-nowrap px-2 py-0.5 text-center font-medium">Level</th>
            {/* Wide enough for the insignia plus the w-52 title field beside it. */}
            <th className="w-64 whitespace-nowrap px-2 py-0.5 font-medium">Rank</th>
            <th className="w-48 whitespace-nowrap px-2 py-0.5 text-center font-medium">Max Soldiers</th>
            <th className="w-48 whitespace-nowrap px-2 py-0.5 text-center font-medium">Max Specialists</th>
            {/* Lock column: left unlabelled, since the padlock in it carries its own non-visual label. */}
            <th className="w-20 px-2 py-0.5" />
            {/* Spacer column: soaks up all the leftover width so the real columns stay packed together on the
                left with no gaps between them, and the empty space falls on the right. */}
            <th className="w-full px-1 py-0.5" />
          </tr>
        </thead>
        <tbody>
          {rows.map((row, rowIndex) => {
            const level = rowIndex + 1;
            // The static insignia for this level in this domain. Undefined (no icon drawn) if the level sits
            // outside the domain's ladder.
            const RankIcon = rankIcon(movementDomain, level);
            return (
              <tr key={rowIndex} className="h-8 border-b border-slate-100 last:border-b-0">
                {/* Column 1 — In Use checkbox. Disabled on a locked level, on an unlocked level with a locked one below it (the run could not reach it), and on level 1, the base of the run. */}
                <td className="px-1 py-0.5 text-center align-middle">
                  <input
                    type="checkbox"
                    checked={row.inUse}
                    disabled={!(row.isUnlocked && rows.slice(0, rowIndex).every((lower) => lower.isUnlocked)) || level === BOTTOM_LEVEL}
                    aria-label={`In use, level ${level}`}
                    onChange={(event) => onToggleInUse(rowIndex, event.target.checked)}
                  />
                </td>

                {/* Column 2 — Level, read-only. */}
                <td className="px-1 py-0.5 text-center align-middle">
                  <span className={readonlyClass}>{level}</span>
                </td>

                {/* Column 3 — the level's static insignia, then its rank title. The icon is decorative, so it's
                    hidden from assistive tech — the title's own label carries the meaning. */}
                <td className="px-1 py-0.5 align-middle">
                  <span className="inline-flex items-center gap-2">
                    {RankIcon && <RankIcon size={18} aria-hidden className={rankIconColourClass(movementDomain)} />}
                    {row.isUnlocked ? (
                      <input
                        type="text"
                        className={rankInputClass}
                        value={row.title}
                        placeholder="Rank title"
                        aria-label={`Rank title, level ${level}`}
                        onChange={(event) => onChangeRow(rowIndex, { title: event.target.value })}
                      />
                    ) : (
                      <span className={readonlyClass}>{row.title}</span>
                    )}
                  </span>
                </td>

                {/* Column 4 — Max Soldiers (hard ceiling), centred. Blank means "no ceiling" — the expected
                    state for the top rank, whose reach is governed by its max number of Units. */}
                <td className="px-1 py-0.5 align-middle text-center">
                  <span className={readonlyClass}>{formatGrouped(row.maxSoldiers)}</span>
                </td>

                {/* Column 5 — Max attached Specialists, centred. */}
                <td className="px-1 py-0.5 align-middle text-center">
                  <span className={readonlyClass}>{row.maxSpecialists === "" ? "—" : row.maxSpecialists}</span>
                </td>

                {/* Column 6 — a padlock while the level is locked, and empty once it is unlocked. */}
                <td className="px-1 py-0.5 align-middle text-center">
                  {!row.isUnlocked && (
                    <FaLock size={14} role="img" aria-label={`Locked, level ${level}`} className="inline-block text-slate-500" />
                  )}
                </td>

                {/* Trailing spacer cell (pairs with the spacer header) so every row's dividers span the full
                    width while the real columns stay left-packed. */}
                <td className="w-full" />
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
