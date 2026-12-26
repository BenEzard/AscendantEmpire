import { forwardRef, useCallback, useEffect, useImperativeHandle, useRef, useState } from "react";

import { inputClass } from "@/components/ui";
import { DOMAIN_TYPE_LABELS } from "@/components/game/domainLabels";
import { apiErrorMessages } from "@/util/apiErrors";
import {
  getOrganisationStructure,
  getOrganisationTags,
  saveOrganisationStructure,
  type OrganisationStructure,
  type OrganisationTag,
  type OrganisationTier,
} from "./militaryApi";
import { MILITARY_CONTENT_HEIGHT, type MilitaryPageHandle } from "./militaryPage";
import MilitaryOrganisationTable from "./MilitaryOrganisationTable";
import {
  type MilitaryOrganisationRow,
  defaultTierName,
  defaultTierPlural,
  describeOverLimitTiers,
  makeClearedMilitaryOrganisationRow,
  MILITARY_ORGANISATION_ROW_COUNT,
} from "./militaryOrganisationRows";

/** A blank tier table (all rows cleared) — the starting point before a structure is loaded. */
function makeEmptyRows(): MilitaryOrganisationRow[] {
  return Array.from({ length: MILITARY_ORGANISATION_ROW_COUNT }, makeClearedMilitaryOrganisationRow);
}

/** Turns a loaded structure's tiers into the editable rows (in-use prefix = the tiers present). */
function toRows(structure: OrganisationStructure): MilitaryOrganisationRow[] {
  const rows = makeEmptyRows();
  for (const tier of structure.tiers) {
    const index = tier.tierIndex - 1;
    if (index >= 0 && index < rows.length) {
      rows[index] = { inUse: true, name: tier.name, namePlural: tier.namePlural ?? defaultTierPlural(tier.name), multiplier: tier.multiplier };
    }
  }
  return rows;
}

/** An in-use row as it is saved: a blank plural becomes the automatic one, and a blank multiplier 1, the least the server accepts. */
function fillBlanks(row: MilitaryOrganisationRow) {
  return {
    ...row,
    namePlural: row.namePlural.trim() === "" ? defaultTierPlural(row.name) : row.namePlural,
    multiplier: row.multiplier === "" ? 1 : row.multiplier,
  };
}

/** Flattens the in-use tier rows back into the tier list the save endpoint expects. */
function toTiers(rows: MilitaryOrganisationRow[]): OrganisationTier[] {
  return rows
    .filter((row) => row.inUse)
    .map(fillBlanks)
    .map(({ name, namePlural, multiplier }, index) => ({ tierIndex: index + 1, name, namePlural, multiplier }));
}

interface MilitaryOrganisationPageProps {
  /** Called with the message for the dialog's footer whenever it changes, or null when there is none. */
  onWarningChange: (warning: string | null) => void;
}

/**
 * Military Organisation page of the Military Advisor dialog.
 *
 * <remarks>
 * <para>
 * A searchable left-hand list holds the MilitaryOrganisationalGroup tags; picking one loads that structure (or the
 * code default, if the player hasn't customised it yet) into the tier table beside it. The page has no Save button
 * of its own — it exposes a `save()` handle (see {@link MilitaryPageHandle}) that the dialog's shared footer
 * Save invokes, so all pages persist together.
 * </para>
 * <para>
 * Edits are kept per group until saved, so the player can change several groups and save them all at once.
 * </para>
 * </remarks>
 */
const MilitaryOrganisationPage = forwardRef<MilitaryPageHandle, MilitaryOrganisationPageProps>(function MilitaryOrganisationPage(
  { onWarningChange },
  ref,
) {
  const [tags, setTags] = useState<OrganisationTag[]>([]);
  const [searchText, setSearchText] = useState("");
  const [selectedTag, setSelectedTag] = useState<OrganisationTag | null>(null);
  // The tag `loadedRows` belongs to; differs from the selected tag while its structure is loading or has failed to load.
  const [loadedTagId, setLoadedTagId] = useState<number | null>(null);
  const requestedTagIdRef = useRef<number | null>(null);
  const saveCountRef = useRef(0);
  const [loadedRows, setLoadedRows] = useState<MilitaryOrganisationRow[]>(makeEmptyRows);
  // Unsaved rows by tag id, holding only the groups the player has changed.
  const [editedRows, setEditedRows] = useState<ReadonlyMap<number, MilitaryOrganisationRow[]>>(new Map());
  const rows = (selectedTag && editedRows.get(selectedTag.id)) ?? loadedRows;
  // Tier cap and per-tier rank titles, derived server-side from the tag's domain rank ladder.
  const [maxTiers, setMaxTiers] = useState<number>(MILITARY_ORGANISATION_ROW_COUNT);
  const [rankTitles, setRankTitles] = useState<string[]>([]);
  const [rankMaxSoldiers, setRankMaxSoldiers] = useState<(number | null)[]>([]);

  const [isLoadingTags, setIsLoadingTags] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [savedNote, setSavedNote] = useState(false);

  // Load the organisation tags once on mount; the server returns them ordered by display name.
  useEffect(() => {
    let cancelled = false;

    (async () => {
      try {
        setIsLoadingTags(true);
        const loaded = await getOrganisationTags();
        if (!cancelled) {
          setTags(loaded);
          setError(null);
        }
      } catch {
        if (!cancelled) {
          setError("Could not load organisation tags.");
        }
      } finally {
        if (!cancelled) {
          setIsLoadingTags(false);
        }
      }
    })();

    return () => {
      cancelled = true;
    };
  }, []);

  async function handleSelectTag(tag: OrganisationTag) {
    if (tag.id === loadedTagId) {
      return;
    }

    requestedTagIdRef.current = tag.id;
    setSelectedTag(tag);
    setLoadedTagId(null);
    setSavedNote(false);
    setError(null);

    // Unled tags have no per-player structure at all — their sizing is authored on the tag (catalogue data)
    // and shown read-only below, so there is nothing to load.
    if (tag.leadershipModel === "Unled") {
      setLoadedRows(makeEmptyRows());
      setLoadedTagId(tag.id);
      return;
    }

    try {
      let structure: OrganisationStructure;
      let saveCountAtRequest: number;
      // A save that finishes mid-request may have made the response out of date, so ask again.
      do {
        saveCountAtRequest = saveCountRef.current;
        structure = await getOrganisationStructure(tag.id);
        // A slower response for a group the player has since moved off must not replace the current one.
        if (requestedTagIdRef.current !== tag.id) {
          return;
        }
      } while (saveCountAtRequest !== saveCountRef.current);
      setLoadedRows(toRows(structure));
      setLoadedTagId(tag.id);
      setMaxTiers(structure.maxTiers);
      setRankTitles(structure.rankTitles);
      setRankMaxSoldiers(structure.rankMaxSoldiers);
    } catch {
      if (requestedTagIdRef.current === tag.id) {
        setError("Could not load the organisation structure.");
      }
    }
  }

  function editRows(update: (previous: MilitaryOrganisationRow[]) => MilitaryOrganisationRow[]) {
    if (selectedTag === null) {
      return;
    }
    setSavedNote(false);
    setEditedRows((previous) => new Map(previous).set(selectedTag.id, update(previous.get(selectedTag.id) ?? loadedRows)));
  }

  function handleChangeRow(rowIndex: number, patch: Partial<MilitaryOrganisationRow>) {
    editRows((previous) =>
      previous.map((row, index) => {
        if (index !== rowIndex) {
          return row;
        }
        // The plural follows the name until the player gives it a value of its own.
        const followsName = patch.name !== undefined && row.namePlural === defaultTierPlural(row.name);
        return { ...row, ...(followsName ? { namePlural: defaultTierPlural(patch.name ?? "") } : {}), ...patch };
      }),
    );
  }

  // In Use toggle with the same clear/cascade rules as the officer table — turning a tier off clears it and
  // every tier below it; turning one on restores its default name. Tier 1 can't be turned off (handled by the
  // table disabling its checkbox), so this only ever runs for tiers 2+.
  function handleToggleInUse(rowIndex: number, inUse: boolean) {
    editRows((previous) =>
      previous.map((row, index) => {
        if (index < rowIndex) {
          return row;
        }
        if (index === rowIndex) {
          if (!inUse) {
            return makeClearedMilitaryOrganisationRow();
          }
          const name = row.name || defaultTierName(index);
          return { ...row, inUse: true, name, namePlural: row.namePlural || defaultTierPlural(name) };
        }
        return inUse ? row : makeClearedMilitaryOrganisationRow();
      }),
    );
  }

  // Only edited groups are saved: saving an untouched default would fix it as the player's own copy.
  const save = useCallback(async () => {
    if (editedRows.size === 0) {
      return;
    }

    setError(null);
    setSavedNote(false);
    const savedRows = new Map<number, MilitaryOrganisationRow[]>();
    const failureReasons = new Map<number, string>();
    await Promise.all(
      [...editedRows].map(async ([tagId, tagRows]) => {
        try {
          await saveOrganisationStructure(tagId, toTiers(tagRows));
          savedRows.set(tagId, tagRows);
        } catch (err) {
          failureReasons.set(tagId, apiErrorMessages(err).join(" "));
        }
      }),
    );
    saveCountRef.current += 1;

    // Anything changed again while the save was in flight stays unsaved.
    setEditedRows((previous) => new Map([...previous].filter(([tagId, tagRows]) => savedRows.get(tagId) !== tagRows)));
    const currentRows = requestedTagIdRef.current === null ? undefined : savedRows.get(requestedTagIdRef.current);
    if (currentRows) {
      setLoadedRows(currentRows.map((row) => (row.inUse ? fillBlanks(row) : row)));
    }

    if (failureReasons.size > 0) {
      const message = tags
        .filter((tag) => failureReasons.has(tag.id))
        .map((tag) => `Could not save ${tag.displayName}: ${failureReasons.get(tag.id)}`)
        .join(" ");
      setError(message);
      throw new Error(message);
    }
    setSavedNote(true);
  }, [editedRows, tags]);

  useImperativeHandle(ref, () => ({ save }), [save]);

  const overLimitTiers = selectedTag !== null && selectedTag.id === loadedTagId ? describeOverLimitTiers(rows, rankMaxSoldiers) : null;
  const warning = overLimitTiers === null ? null : `${selectedTag?.displayName}: ${overLimitTiers}.`;

  useEffect(() => {
    onWarningChange(warning);
    return () => onWarningChange(null);
  }, [warning, onWarningChange]);

  const normalisedSearch = searchText.trim().toLowerCase();
  const shownTags = tags.filter((tag) => tag.displayName.toLowerCase().includes(normalisedSearch));

  return (
    <div className="flex gap-4" style={{ height: MILITARY_CONTENT_HEIGHT }}>
      <aside className="flex w-56 flex-none flex-col gap-2" aria-label="Organisation groups">
        <input
          type="search"
          className={inputClass}
          placeholder="Search organisation groups…"
          aria-label="Search organisation groups"
          value={searchText}
          onChange={(event) => setSearchText(event.target.value)}
        />
        <div className="min-h-0 flex-1 overflow-y-auto rounded-md border border-slate-200 bg-white">
          {isLoadingTags && <p className="px-3 py-2 text-sm text-slate-500">Loading…</p>}
          {tags.length > 0 && shownTags.length === 0 && <p className="px-3 py-2 text-sm text-slate-500">No groups match.</p>}
          {shownTags.map((tag) => {
            const isSelected = tag.id === selectedTag?.id;
            return (
              <button
                key={tag.id}
                type="button"
                aria-pressed={isSelected}
                className={`block w-full border-b border-slate-200 px-3 py-1.5 text-left text-sm last:border-b-0 ${isSelected ? "nav-item-selected font-semibold" : "hover:bg-slate-50"}`}
                onClick={() => handleSelectTag(tag)}>
                {tag.displayName}
              </button>
            );
          })}
        </div>
      </aside>

      <div className="flex min-w-0 flex-1 flex-col gap-3 overflow-auto">
        <div>
          <div className="flex items-center justify-between">
            <h2 className="text-xl font-semibold text-slate-800">Military Organisation</h2>
            {savedNote && <span className="text-sm text-green-600">Saved.</span>}
            {error && <span className="text-sm text-red-600">{error}</span>}
          </div>
          <p className="text-sm text-slate-500">Customise the names and sizes of your military organisations in the defined groups.</p>
        </div>
        {selectedTag !== null && <h3 className="text-base font-semibold text-slate-800">{selectedTag.displayName}</h3>}

        {selectedTag === null ? (
          <p className="text-sm text-slate-500">Choose an organisation group from the list to edit its structure.</p>
        ) : selectedTag.leadershipModel === "Unled" ? (
          // Unled organisations have no officers and no tier structure; their sizing is authored on the tag
          // itself (base quantum / default / max) and is read-only here. See the design doc's "Leadership
          // model" section.
          <div className="flex flex-col gap-2">
            <p className="text-xs text-slate-500">
              {selectedTag.movementDomain ? `Domain: ${DOMAIN_TYPE_LABELS[selectedTag.movementDomain]} · ` : ""}
              Unled — this organisation has no officers and no tier structure. Units are any whole multiple of the base size, up to the maximum; sizes
              are fixed by the game and cannot be edited.
            </p>
            <div className="flex gap-6 rounded-md border border-slate-200 bg-slate-50 px-4 py-3 text-sm text-slate-700">
              <span>
                Base (quantum): <span className="font-semibold">{selectedTag.unledBaseSize ?? "—"}</span>
              </span>
              <span>
                Default: <span className="font-semibold">{selectedTag.unledDefaultSize ?? "—"}</span>
              </span>
              <span>
                Maximum: <span className="font-semibold">{selectedTag.unledMaxSize ?? "—"}</span>
              </span>
            </div>
          </div>
        ) : selectedTag.id !== loadedTagId ? (
          error === null && <p className="text-sm text-slate-500">Loading…</p>
        ) : (
          <>
            <p className="text-xs text-slate-500">
              {selectedTag.movementDomain
                ? `Domain: ${DOMAIN_TYPE_LABELS[selectedTag.movementDomain]}`
                : "This organisation group has no movement domain set, so its tiers aren't capped by a rank ladder."}
            </p>
            <MilitaryOrganisationTable
              rows={rows}
              maxTiers={maxTiers}
              rankTitles={rankTitles}
              rankMaxSoldiers={rankMaxSoldiers}
              movementDomain={selectedTag.movementDomain}
              onChangeRow={handleChangeRow}
              onToggleInUse={handleToggleInUse}
            />
          </>
        )}
      </div>
    </div>
  );
});

export default MilitaryOrganisationPage;
