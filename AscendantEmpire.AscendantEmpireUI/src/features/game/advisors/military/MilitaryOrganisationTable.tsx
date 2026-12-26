import { rankIcon, rankIconColourClass } from "@/components/game/rankIcons";
import { HintIcon } from "@/components/ui";
import type { DomainType } from "@/features/unitdesign/types/UnitComponent";
import { computeSizes, TIER_NAME_MAX_LENGTH, type CountValue, type MilitaryOrganisationRow } from "./militaryOrganisationRows";

interface MilitaryOrganisationTableProps {
  /** The rows to render (one per tier). */
  rows: MilitaryOrganisationRow[];
  /** The maximum number of tiers permitted, derived from the tag's domain rank ladder. */
  maxTiers: number;
  /** In-use rank titles for the domain, in level order (index 0 = level 1); empty when the tag has no domain. */
  rankTitles: string[];
  /** Troop ceilings aligned with rankTitles (index 0 = tier 1); null is unbounded, and empty when the tag has no domain. */
  rankMaxSoldiers: (number | null)[];
  /** The tag's movement domain, used to pick each tier's static rank insignia. Null falls back to Land. */
  movementDomain: DomainType | null;
  /** Called with a row index and a partial patch when an editable cell in that row changes. */
  onChangeRow: (rowIndex: number, patch: Partial<MilitaryOrganisationRow>) => void;
  /** Called when a row's In Use checkbox is toggled; the page owns the clear/cascade behaviour. */
  onToggleInUse: (rowIndex: number, inUse: boolean) => void;
}

/** Shared class for the editable text/number inputs, matching the app's light form fields. */
const inputClass = "w-full rounded border border-slate-300 px-2 py-0.5 text-sm";

/**
 * The Tier Name and Tier Plural fields, which carry their own width rather than filling their cells.
 *
 * <remarks>
 * The spacer column is width:100%, so it takes every spare pixel and leaves the real columns at their
 * content's minimum width - a declared width on the header alone buys nothing. Sizing the field itself is
 * what sets the column.
 * </remarks>
 */
const tierNameInputClass = "w-28 rounded border border-slate-300 px-2 py-0.5 text-sm";

/** Shared class for read-only cell values, rendered as muted plain text. */
const readonlyClass = "text-sm text-slate-500";

const FAN_OUT_HINT = "Tier 1: the base number of troops. Each tier above: how many of the tier below make up one formation.";

const TROOPS_HINT = "Number of troops in this formation, followed by the maximum its commanding rank can lead.";

/** Parses a number input's text into a count, leaving a blank field empty so it can be cleared while typing. */
function parseCount(value: string): CountValue {
  if (value === "") {
    return "";
  }
  const parsed = parseInt(value, 10);
  return Number.isNaN(parsed) ? "" : parsed;
}

/**
 * The editable organisation-hierarchy table for a single tag.
 *
 * <remarks>
 * <para>
 * Columns: In Use (checkbox), Tier (read-only 1..N — the positional rank level), Rank (the domain's rank title
 * for that level, with its static insignia), Tier Name and Tier Plural (editable), Base / Fan-out (tier 1 base troops, tiers
 * above the sub-formation count), and Troops (a read-only compounding calculation). The number of tiers that
 * can be turned on is capped at <c>maxTiers</c> (from the domain's rank ladder).
 * </para>
 * </remarks>
 */
export default function MilitaryOrganisationTable({
  rows,
  maxTiers,
  rankTitles,
  rankMaxSoldiers,
  movementDomain,
  onChangeRow,
  onToggleInUse,
}: MilitaryOrganisationTableProps) {
  const sizes = computeSizes(rows);

  // The first not-in-use tier. In-use tiers form a contiguous prefix (unticking cascades down), so this is the
  // single "next" row we still show — as a checkbox only — to let the user add that tier. -1 means all in use.
  const firstOffIndex = rows.findIndex((row) => !row.inUse);

  return (
    <div className="rounded-md border border-slate-200">
      <table className="w-full text-sm">
        <thead>
          <tr className="border-b border-slate-200 text-left text-xs text-slate-500">
            <th className="w-16 whitespace-nowrap px-2 py-0.5 text-center font-medium">In Use</th>
            <th className="w-14 whitespace-nowrap px-2 py-0.5 text-center font-medium">Tier</th>
            <th className="whitespace-nowrap px-2 py-0.5 font-medium">Rank</th>
            <th className="whitespace-nowrap px-2 py-0.5 font-medium">Tier Name</th>
            <th className="whitespace-nowrap px-2 py-0.5 font-medium">Tier Plural</th>
            <th className="whitespace-nowrap px-2 py-0.5 font-medium">
              <span className="inline-flex items-center gap-1">
                Base / Fan-out
                <HintIcon hint={FAN_OUT_HINT} />
              </span>
            </th>
            <th className="whitespace-nowrap px-2 py-0.5 font-medium">
              {/* Sized here rather than on the th, whose width the spacer column overrides. */}
              <span className="inline-flex w-32 items-center gap-1">
                Troops
                <HintIcon hint={TROOPS_HINT} />
              </span>
            </th>
            {/* Spacer soaks up leftover width so the real columns stay packed on the left. */}
            <th className="w-full px-2 py-0.5" />
          </tr>
        </thead>
        <tbody>
          {rows.map((row, rowIndex) => {
            // Rows below the first not-in-use tier are hidden — only that next row's checkbox is offered.
            if (firstOffIndex !== -1 && rowIndex > firstOffIndex) {
              return null;
            }
            // Also hide the "add next tier" checkbox once the in-use count has reached the domain's cap
            // (firstOffIndex equals the number of in-use rows).
            if (firstOffIndex !== -1 && rowIndex === firstOffIndex && firstOffIndex >= maxTiers) {
              return null;
            }
            const isFirstRow = rowIndex === 0;
            // The domain's rank title for this tier's level (tier k ↔ rank level k). Falls back to a dash when
            // the tag has no domain (no titles supplied).
            const rankTitle = rankTitles[rowIndex] ?? "—";
            // The static insignia for that same level. Undefined (no icon drawn) if the level sits outside
            // the domain's ladder.
            const RankIcon = rankIcon(movementDomain, rowIndex + 1);
            // The commanding rank's troop ceiling. Null or missing means unbounded; the bound is inclusive, as on the server.
            const ceiling = rankMaxSoldiers[rowIndex];
            const exceedsCeiling = ceiling != null && sizes[rowIndex] > ceiling;
            const sizeText = sizes[rowIndex].toLocaleString("en-US");
            return (
              <tr key={rowIndex} className="h-8 border-b border-slate-100 last:border-b-0">
                {/* Column 1 — In Use checkbox. Always shown, even when the rest of the row is hidden. */}
                <td className="px-2 py-0.5 text-center align-middle">
                  <input
                    type="checkbox"
                    checked={row.inUse}
                    // Tier 1 is mandatory — a hierarchy always has at least one tier — so its checkbox is fixed on.
                    disabled={isFirstRow}
                    aria-label={`In use, tier ${rowIndex + 1}`}
                    onChange={(event) => onToggleInUse(rowIndex, event.target.checked)}
                  />
                </td>

                {!row.inUse ? (
                  <>
                    <td className="px-2 py-0.5" />
                    <td className="px-2 py-0.5" />
                    <td className="px-2 py-0.5" />
                    <td className="px-2 py-0.5" />
                    <td className="px-2 py-0.5" />
                    <td className="px-2 py-0.5" />
                  </>
                ) : (
                  <>
                    {/* Column 2 — Tier (read-only). Also the positional officer rank level. */}
                    <td className="px-2 py-0.5 text-center align-middle">
                      <span className={readonlyClass}>{rowIndex + 1}</span>
                    </td>

                    {/* Column 3 — Rank insignia and title for this tier's level (read-only, from the domain's
                        ladder). The icon is decorative — the title beside it is the accessible text. */}
                    <td className="px-2 py-0.5 align-middle">
                      <span className={`inline-flex w-36 items-center gap-1.5 ${readonlyClass}`}>
                        {/* The icon carries the domain's metal, so it doesn't inherit the muted title colour. */}
                        {RankIcon && <RankIcon size={16} aria-hidden className={rankIconColourClass(movementDomain)} />}
                        {rankTitle}
                      </span>
                    </td>

                    {/* Column 4 — Tier Name, editable. */}
                    <td className="px-2 py-0.5 align-middle">
                      <input
                        type="text"
                        className={tierNameInputClass}
                        value={row.name}
                        maxLength={TIER_NAME_MAX_LENGTH}
                        placeholder="Tier name"
                        aria-label={`Tier name, tier ${rowIndex + 1}`}
                        onChange={(event) => onChangeRow(rowIndex, { name: event.target.value })}
                      />
                    </td>

                    {/* Column 5 — Tier Plural, editable. */}
                    <td className="px-2 py-0.5 align-middle">
                      <input
                        type="text"
                        className={tierNameInputClass}
                        value={row.namePlural}
                        maxLength={TIER_NAME_MAX_LENGTH}
                        placeholder="Tier plural"
                        aria-label={`Tier plural, tier ${rowIndex + 1}`}
                        onChange={(event) => onChangeRow(rowIndex, { namePlural: event.target.value })}
                      />
                    </td>

                    {/* Column 6 — Base troops (tier 1) or fan-out (tiers above). */}
                    <td className="px-2 py-0.5 align-middle">
                      <input
                        type="number"
                        min={1}
                        className={inputClass}
                        value={row.multiplier}
                        placeholder={isFirstRow ? "Base" : "×"}
                        aria-label={isFirstRow ? "Base troops, tier 1" : `Fan-out, tier ${rowIndex + 1}`}
                        onChange={(event) => onChangeRow(rowIndex, { multiplier: parseCount(event.target.value) })}
                      />
                    </td>

                    {/* Column 7 — Troops, a read-only compounding calculation. */}
                    <td className="px-2 py-0.5 align-middle">
                      <span
                        className={exceedsCeiling ? "text-sm font-medium text-red-600" : readonlyClass}
                        aria-label={`Troops, tier ${rowIndex + 1}`}
                        aria-invalid={exceedsCeiling ? true : undefined}>
                        {sizeText}
                        {ceiling != null && ` / ${ceiling.toLocaleString("en-US")}`}
                      </span>
                    </td>
                  </>
                )}

                {/* Trailing spacer cell so every row's dividers span the full width. */}
                <td className="w-full" />
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
