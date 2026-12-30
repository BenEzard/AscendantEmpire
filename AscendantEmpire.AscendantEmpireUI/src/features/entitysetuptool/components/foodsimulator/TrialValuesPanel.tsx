import { Fragment } from "react";
import { Alert, Button, CollapsibleSection } from "@/components/ui";
import type { TrialChanges, TrialField, TrialSection } from "../../tools/foodSimulatorTrialFields";
import NumberBox from "./NumberBox";

interface TrialValuesPanelProps {
  sections: TrialSection[];
  changes: TrialChanges;
  onChange: (changes: TrialChanges) => void;
  openSectionKeys: string[];
  onToggleSection: (key: string) => void;
}

function without(changes: TrialChanges, fields: TrialField[]): TrialChanges {
  const keys = new Set(fields.map((field) => field.key));

  return Object.fromEntries(Object.entries(changes).filter(([key]) => !keys.has(key)));
}

/** Every value a trial can change, starting at the game's own. */
export default function TrialValuesPanel({ sections, changes, onChange, openSectionKeys, onToggleSection }: TrialValuesPanelProps) {
  function changeField(field: TrialField, value: number) {
    const others = without(changes, [field]);

    onChange(value === field.current ? others : { ...others, [field.key]: value });
  }

  return (
    <div className="space-y-3">
      <Alert variant="info">
        <p>Trial values are not saved. Beside each one is where a lasting change to it is made.</p>
        <p className="mt-1">
          Copy a change made in the Biome Manager or the MapResource Type Manager (in the Map Editor) to the seed too, or the next Database &gt; Seed overwrites it.
        </p>
      </Alert>

      <div className="flex justify-end">
        <Button variant="outline-secondary" disabled={Object.keys(changes).length === 0} onClick={() => onChange({})}>
          Reset all
        </Button>
      </div>

      {sections.map((section) => {
        const changedFields = section.fields.filter((field) => field.key in changes);
        const shownFields = section.fields.filter((field) => field.isInScenario || field.key in changes);

        return (
          <CollapsibleSection
            key={section.key}
            title={changedFields.length === 0 ? section.title : `${section.title} (${changedFields.length} changed)`}
            isOpen={openSectionKeys.includes(section.key)}
            onToggle={() => onToggleSection(section.key)}>
            {shownFields.length === 0 && <p className="text-sm text-slate-600">Nothing in the scenario uses these.</p>}

            {shownFields.map((field, index) => {
              const isChanged = field.key in changes;
              const name = field.group === undefined ? field.label : `${field.group}: ${field.label}`;

              return (
                <Fragment key={field.key}>
                  {field.group !== undefined && field.group !== shownFields[index - 1]?.group && (
                    <h4 className="mt-2 mb-1 text-sm font-semibold text-slate-800">{field.group}</h4>
                  )}
                  <div className={`mb-1 grid grid-cols-12 items-center gap-2 rounded px-1 py-0.5 ${isChanged ? "bg-amber-100" : ""}`}>
                    <div className="col-span-6 text-sm text-slate-700">
                      {field.label}
                      {field.unit === "%" ? " (%)" : ""}
                      <span className="block text-xs text-slate-500">{field.source}</span>
                    </div>
                    <div className="col-span-3">
                      <NumberBox label={name} isWhole={field.isWhole} value={changes[field.key] ?? field.current} onChange={(value) => changeField(field, value)} />
                    </div>
                    <div className="col-span-3 text-xs text-slate-600">
                      {isChanged && (
                        <>
                          Now {field.current}
                          <button
                            type="button"
                            aria-label={`Reset ${name}`}
                            className="ml-2 underline hover:text-slate-900"
                            onClick={() => onChange(without(changes, [field]))}>
                            Reset
                          </button>
                        </>
                      )}
                    </div>
                  </div>
                </Fragment>
              );
            })}

            {changedFields.length > 0 && (
              <div className="mt-2 flex justify-end">
                <Button variant="outline-secondary" onClick={() => onChange(without(changes, section.fields))}>
                  Reset {section.title}
                </Button>
              </div>
            )}
          </CollapsibleSection>
        );
      })}
    </div>
  );
}
