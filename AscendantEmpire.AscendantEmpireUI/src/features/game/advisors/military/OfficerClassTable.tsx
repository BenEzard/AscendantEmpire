import { FaLock } from "react-icons/fa6";

import { rankIcon, rankIconColourClass } from "@/components/game/rankIcons";
import { Tooltip } from "@/components/ui";
import type { DomainType } from "@/features/unitdesign/types/UnitComponent";
import type { CountValue, OfficerRow } from "./officerRows";

/** The bottom level can never be turned off, because an in-use set with nothing in it is refused. */
const BOTTOM_LEVEL = 1;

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

const LOWER_RANK_LOCKED_HINT = "Unlock the ranks below this one first.";

const technologyListFormat = new Intl.ListFormat("en-US", { type: "disjunction" });

/** What the player must do to unlock a locked level, or undefined when the server hasn't said. */
function describeUnlock(technologyNames: string[] | null): string | undefined {
  if (technologyNames === null) {
    return undefined;
  }
  return technologyNames.length === 0
    ? "This rank can't be unlocked yet."
    : `Discover ${technologyListFormat.format(technologyNames)} to unlock this rank.`;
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
            <th className="w-48 whitespace-nowrap px-2 py-0.5 text-center font-medium">Max Troops</th>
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
            const hasLockedLowerLevel = rows.slice(0, rowIndex).some((lower) => !lower.isUnlocked);
            const inUseHint = row.isUnlocked && hasLockedLowerLevel ? LOWER_RANK_LOCKED_HINT : undefined;
            // Level 1 needs no technology, so it is only ever locked by old game data and has nothing to advise.
            const unlockHint = level === BOTTOM_LEVEL ? undefined : describeUnlock(row.unlockingTechnologyNames);
            return (
              <tr key={rowIndex} className="h-8 border-b border-slate-100 last:border-b-0">
                {/* Column 1 — In Use checkbox. Disabled on a locked level, on an unlocked level with a locked one below it (the run could not reach it), and on level 1, the base of the run. */}
                <td className="px-1 py-0.5 text-center align-middle">
                  <Tooltip content={inUseHint}>
                    <input
                      type="checkbox"
                      // Browsers can swallow hover on a disabled input, so let it through to the tooltip's wrapper.
                      className={inUseHint && "pointer-events-none"}
                      checked={row.inUse}
                      disabled={!row.isUnlocked || hasLockedLowerLevel || level === BOTTOM_LEVEL}
                      aria-label={`In use, level ${level}`}
                      aria-description={inUseHint}
                      onChange={(event) => onToggleInUse(rowIndex, event.target.checked)}
                    />
                  </Tooltip>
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

                {/* Column 4 — Max Troops (hard ceiling), centred. Blank means "no ceiling" — the expected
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
                    <Tooltip content={unlockHint}>
                      <FaLock size={14} role="img" aria-label={`Locked, level ${level}`} aria-description={unlockHint} className="inline-block text-slate-500" />
                    </Tooltip>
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
