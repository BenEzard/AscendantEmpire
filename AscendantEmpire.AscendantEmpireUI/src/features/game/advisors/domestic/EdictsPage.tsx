import { forwardRef, useCallback, useEffect, useImperativeHandle, useState } from "react";

import { HintIcon, WholeNumberSlider } from "@/components/ui";
import { apiErrorMessages } from "@/util/apiErrors";
import { getEdicts, RATION_OPTIONS, saveEdicts, type Edicts, type Ration } from "./domesticApi";

/** The imperative handle the Edicts page exposes, so the Domestic Advisor's footer Save can save it. */
export interface EdictsPageHandle {
  /** Saves the page's edits, if it has any. Resolves when the save completes or fails, having shown its own error. */
  save: () => Promise<void>;
}

const RATIONS_HINT = "The share of its food requirement each group is fed. A short ration saves food but costs work and children.";

/** What a population row is called on the page: Civilians alone, a subjugated status by its nationality. */
function groupLabel(group: Edicts["populations"][number]): string {
  return group.isCivilians ? group.assetName : `${group.assetName} — ${group.nationalityName}`;
}

function RationSlider({ label, value, onChange }: { label: string; value: Ration; onChange: (ration: Ration) => void }) {
  return (
    <WholeNumberSlider
      ariaLabel={`Ration, ${label}`}
      min={0}
      max={RATION_OPTIONS.length - 1}
      value={RATION_OPTIONS.findIndex((option) => option.value === value)}
      formatValue={(index) => RATION_OPTIONS[index].label}
      onChange={(index) => onChange(RATION_OPTIONS[index].value)}
    />
  );
}

/**
 * Edicts page of the Domestic Advisor dialog.
 *
 * <remarks>
 * <para>
 * One ration slider for the player's Forces, one for their Civilians and one per subjugated status and nationality they hold. A ration is a share of the
 * group's food requirement: it scales what the group eats, how much it works and how many children it has. The dialog's footer Save sends every row
 * together, and sends nothing while the page is unchanged.
 * </para>
 * </remarks>
 */
const EdictsPage = forwardRef<EdictsPageHandle>(function EdictsPage(_props, ref) {
  const [edicts, setEdicts] = useState<Edicts | null>(null);
  const [isDirty, setIsDirty] = useState(false);
  const [errors, setErrors] = useState<string[]>([]);
  const [savedNote, setSavedNote] = useState(false);

  useEffect(() => {
    let cancelled = false;

    (async () => {
      try {
        const loaded = await getEdicts();
        if (!cancelled) {
          setEdicts(loaded);
        }
      } catch (error) {
        if (!cancelled) {
          setErrors(apiErrorMessages(error));
        }
      }
    })();

    return () => {
      cancelled = true;
    };
  }, []);

  function change(next: Edicts) {
    setEdicts(next);
    setIsDirty(true);
    setSavedNote(false);
  }

  const save = useCallback(async () => {
    if (!edicts || !isDirty) {
      return;
    }

    setErrors([]);
    try {
      await saveEdicts({
        forceRation: edicts.forceRation,
        populations: edicts.populations.map((group) => ({ assetId: group.assetId, nationalityPlayerId: group.nationalityPlayerId, ration: group.ration })),
      });
      setIsDirty(false);
      setSavedNote(true);
    } catch (error) {
      setErrors(apiErrorMessages(error));
    }
  }, [edicts, isDirty]);

  useImperativeHandle(ref, () => ({ save }), [save]);

  return (
    <div className="flex flex-col gap-3">
      <div className="flex items-center justify-between">
        <h2 className="text-xl font-semibold text-slate-800">Edicts</h2>
        {savedNote && <span className="text-sm text-green-600">Saved.</span>}
      </div>

      {errors.map((error) => (
        <p key={error} className="text-sm text-red-600">
          {error}
        </p>
      ))}

      {edicts === null ? (
        errors.length === 0 && <p className="text-sm text-slate-500">Loading…</p>
      ) : (
        <>
          <h3 className="flex items-center gap-1.5 text-sm font-semibold text-slate-700">
            Rations
            <HintIcon hint={RATIONS_HINT} />
          </h3>
          <table className="text-sm">
            <tbody>
              <tr>
                <td className="py-1 pr-4">Forces</td>
                <td className="w-full">
                  <RationSlider label="Forces" value={edicts.forceRation} onChange={(ration) => change({ ...edicts, forceRation: ration })} />
                </td>
              </tr>
              {edicts.populations.map((group, index) => (
                <tr key={`${group.assetId}:${group.nationalityPlayerId}`}>
                  <td className="whitespace-nowrap py-1 pr-4">{groupLabel(group)}</td>
                  <td className="w-full">
                    <RationSlider
                      label={groupLabel(group)}
                      value={group.ration}
                      onChange={(ration) =>
                        change({ ...edicts, populations: edicts.populations.map((row, rowIndex) => (rowIndex === index ? { ...row, ration } : row)) })
                      }
                    />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </div>
  );
});

export default EdictsPage;
