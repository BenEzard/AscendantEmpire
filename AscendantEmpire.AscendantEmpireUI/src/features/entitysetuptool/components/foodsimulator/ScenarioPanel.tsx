import { FieldRow, inputClass } from "@/components/ui";
import type { FoodSimulationScenario, FoodSimulatorValues, Ration } from "../../api/foodSimulatorApi";
import { RATION_LABELS } from "../../tools/foodSimulatorTrialFields";
import LandEditor, { type LandEditorProps } from "./LandEditor";
import NumberBox from "./NumberBox";

/** Everything in a scenario but its land and its technologies, which are edited apart. */
export type ScenarioSettings = Omit<FoodSimulationScenario, "foundingTile" | "surroundingTiles" | "technologies">;

interface ScenarioPanelProps {
  settings: ScenarioSettings;
  onSettingsChange: (settings: ScenarioSettings) => void;
  values: FoodSimulatorValues;
  land: LandEditorProps;
}

export default function ScenarioPanel({ settings, onSettingsChange, values, land }: ScenarioPanelProps) {
  const change = (changes: Partial<ScenarioSettings>) => onSettingsChange({ ...settings, ...changes });

  const rationSelect = (label: string, value: Ration, onChange: (ration: Ration) => void) => (
    <FieldRow label={label}>
      <select aria-label={label} className={inputClass} value={value} onChange={(event) => onChange(event.target.value as Ration)}>
        {values.rations.map(({ ration }) => (
          <option key={ration} value={ration}>
            {RATION_LABELS[ration]}
          </option>
        ))}
      </select>
    </FieldRow>
  );

  return (
    <div className="space-y-4">
      <section>
        <h3 className="mb-2 text-sm font-semibold text-slate-900">Settler</h3>
        <FieldRow label="Rounds to play" hint={`At most ${values.maxRounds}`}>
          <NumberBox label="Rounds to play" isWhole min={1} max={values.maxRounds} value={settings.rounds} onChange={(rounds) => change({ rounds })} />
        </FieldRow>
        <FieldRow label="Starting troops">
          <NumberBox label="Starting troops" isWhole min={1} value={settings.startingTroops} onChange={(startingTroops) => change({ startingTroops })} />
        </FieldRow>
        <FieldRow label="Starting Forage">
          <NumberBox label="Starting Forage" min={0} value={settings.startingForage} onChange={(startingForage) => change({ startingForage })} />
        </FieldRow>
        <FieldRow label="Founds on Turn">
          <NumberBox label="Founds on Turn" isWhole min={1} value={settings.foundOnRound} onChange={(foundOnRound) => change({ foundOnRound })} />
        </FieldRow>
        <FieldRow label="Moves every Turn until then" hint="Forages a fresh tile each Turn instead of staying on one">
          <input
            type="checkbox"
            aria-label="Moves every Turn until then"
            checked={settings.movesUntilFounding}
            onChange={(event) => change({ movesUntilFounding: event.target.checked })}
          />
        </FieldRow>
        <FieldRow label="Movement left when founding (%)">
          <NumberBox
            label="Movement left when founding (%)"
            min={0}
            max={100}
            value={settings.movementLeftWhenFoundingPercent}
            onChange={(movementLeftWhenFoundingPercent) => change({ movementLeftWhenFoundingPercent })}
          />
        </FieldRow>
        {rationSelect("Settler ration", settings.forceRation, (forceRation) => change({ forceRation }))}
        {rationSelect("Village ration", settings.civilianRation, (civilianRation) => change({ civilianRation }))}
        <FieldRow label="Golden age" hint="Starts when the village is finished, as a Player's first one does">
          <input
            type="checkbox"
            aria-label="Golden age"
            checked={settings.hasGoldenAge}
            onChange={(event) => change({ hasGoldenAge: event.target.checked })}
          />
        </FieldRow>
      </section>

      <section>
        <h3 className="mb-2 text-sm font-semibold text-slate-900">Land</h3>
        <LandEditor {...land} />
      </section>
    </div>
  );
}
