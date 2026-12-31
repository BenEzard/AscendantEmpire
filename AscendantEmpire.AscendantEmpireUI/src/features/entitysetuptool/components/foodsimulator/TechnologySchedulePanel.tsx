import { Alert, Button, inputClass } from "@/components/ui";
import type { BiomeType } from "@/types/map/Biome";
import type { ExtractionMethod } from "@/types/map/MapResource";
import { TILE_RESOURCE_LABELS } from "@/util/tileResourceLabels";
import type { FoodSimulationScenario, FoodSimulatorValues } from "../../api/foodSimulatorApi";
import type { CatalogueTechnology, TileResource } from "../../api/technologyApi";
import type { ModifierKind, TrialModifier } from "../../tools/foodSimulatorModifiers";
import type { TrialFieldNames } from "../../tools/foodSimulatorTrialFields";
import NumberBox from "./NumberBox";

type ScheduledTechnology = FoodSimulationScenario["technologies"][number];

const KIND_LABELS: Record<ModifierKind, string> = { yield: "Yield", labour: "Labour requirement", takeRate: "Take rate", patchYield: "MapResource yield" };

/** Null for a kind with no flat part. */
const FLAT_LABELS: Record<ModifierKind, string | null> = { yield: "Flat amount", labour: "Flat workers", takeRate: "Percentage points", patchYield: null };

interface TechnologySchedulePanelProps {
  values: FoodSimulatorValues;
  names: TrialFieldNames;
  catalogue: CatalogueTechnology[];
  technologies: ScheduledTechnology[];
  onTechnologiesChange: (technologies: ScheduledTechnology[]) => void;
  modifiers: TrialModifier[];
  onModifiersChange: (modifiers: TrialModifier[]) => void;
}

/** What arrives during the run: technologies, which count in both runs, and hand-entered modifiers, which count in the trial's alone. */
export default function TechnologySchedulePanel({
  values,
  names,
  catalogue,
  technologies,
  onTechnologiesChange,
  modifiers,
  onModifiersChange,
}: TechnologySchedulePanelProps) {
  const nameOf = (id: number) => catalogue.find((technology) => technology.id === id)?.displayName ?? `Technology ${id}`;

  const addableIds = values.schedulableTechnologyIds
    .filter((id) => !technologies.some((technology) => technology.technologyId === id))
    .sort((a, b) => nameOf(a).localeCompare(nameOf(b)));

  const resources = [...new Set(values.biomes.flatMap((biome) => biome.baseYields.map((baseYield) => baseYield.resource)))];

  // The game gives a Distribution no yield bonus.
  const bonusTypes = values.mapResourceTypes.filter((type) => !type.isDistribution);

  function addModifier() {
    const id = Math.max(0, ...modifiers.map((modifier) => modifier.id)) + 1;

    onModifiersChange([
      ...modifiers,
      {
        id,
        kind: "yield",
        fromRound: 1,
        resource: resources[0] ?? "Forage",
        mapResourceTypeId: bonusTypes[0]?.id ?? 0,
        biome: null,
        method: null,
        flat: 0,
        percent: 0,
      },
    ]);
  }

  function changeModifier(id: number, changes: Partial<TrialModifier>) {
    onModifiersChange(modifiers.map((modifier) => (modifier.id === id ? { ...modifier, ...changes } : modifier)));
  }

  return (
    <div className="space-y-4">
      <Alert variant="info">
        &quot;From Round N&quot; means from Round N&apos;s harvest, which is the Round after the game would discover the technology. Round 1 means held from the start.
      </Alert>

      <section aria-label="Technologies">
        <h3 className="text-sm font-semibold text-slate-900">Technologies: count in both runs</h3>
        <p className="mb-2 text-xs text-slate-600">Only technologies that grant a yield bonus or let a MapResource be extracted are listed.</p>

        {technologies.map((technology) => {
          const name = nameOf(technology.technologyId);

          return (
            <div key={technology.technologyId} className="mb-2 grid grid-cols-12 items-center gap-2 text-sm">
              <span className="col-span-5">{name}</span>
              <span className="col-span-2 text-xs text-slate-600">From Round</span>
              <div className="col-span-2">
                <NumberBox
                  label={`${name}: From Round`}
                  isWhole
                  min={1}
                  value={technology.fromRound}
                  onChange={(fromRound) =>
                    onTechnologiesChange(technologies.map((existing) => (existing === technology ? { ...existing, fromRound } : existing)))
                  }
                />
              </div>
              <Button
                variant="outline-secondary"
                className="col-span-3"
                aria-label={`Remove ${name}`}
                onClick={() => onTechnologiesChange(technologies.filter((existing) => existing !== technology))}>
                Remove
              </Button>
            </div>
          );
        })}

        <select
          aria-label="Add a technology"
          className={inputClass}
          value=""
          onChange={(event) => onTechnologiesChange([...technologies, { technologyId: Number(event.target.value), fromRound: 1 }])}>
          <option value="" disabled>
            Add a technology
          </option>
          {addableIds.map((id) => (
            <option key={id} value={id}>
              {nameOf(id)}
            </option>
          ))}
        </select>
      </section>

      <section aria-label="Modifiers">
        <h3 className="text-sm font-semibold text-slate-900">Modifiers: count in the trial only</h3>
        <p className="mb-2 text-xs text-slate-600">For trying out a bonus no technology grants yet. Lasting ones are made in the seed. A MapResource yield counts at half its maximum, which is what the game&apos;s roll averages.</p>

        {modifiers.map((modifier, index) => {
          const name = `Modifier ${index + 1}`;
          const flatLabel = FLAT_LABELS[modifier.kind];
          const percentLabel = modifier.kind === "patchYield" ? "Up to percent" : "Percent";

          return (
            <div key={modifier.id} className="mb-2 rounded border border-slate-200 bg-amber-50 p-2">
              <div className="mb-2 grid grid-cols-2 gap-2 text-xs text-slate-600">
                <label>
                  Changes
                  <select
                    aria-label={`${name}: Changes`}
                    className={inputClass}
                    value={modifier.kind}
                    onChange={(event) => changeModifier(modifier.id, { kind: event.target.value as ModifierKind })}>
                    {(Object.keys(KIND_LABELS) as ModifierKind[]).map((kind) => (
                      <option key={kind} value={kind}>
                        {KIND_LABELS[kind]}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  From Round
                  <NumberBox
                    label={`${name}: From Round`}
                    isWhole
                    min={1}
                    value={modifier.fromRound}
                    onChange={(fromRound) => changeModifier(modifier.id, { fromRound })}
                  />
                </label>
                {modifier.kind === "yield" && (
                  <label>
                    Resource
                    <select
                      aria-label={`${name}: Resource`}
                      className={inputClass}
                      value={modifier.resource}
                      onChange={(event) => changeModifier(modifier.id, { resource: event.target.value as TileResource })}>
                      {resources.map((resource) => (
                        <option key={resource} value={resource}>
                          {TILE_RESOURCE_LABELS[resource]}
                        </option>
                      ))}
                    </select>
                  </label>
                )}
                {modifier.kind === "patchYield" && (
                  <label>
                    MapResource
                    <select
                      aria-label={`${name}: MapResource`}
                      className={inputClass}
                      value={modifier.mapResourceTypeId}
                      onChange={(event) => changeModifier(modifier.id, { mapResourceTypeId: Number(event.target.value) })}>
                      {bonusTypes.map(({ id }) => (
                        <option key={id} value={id}>
                          {names.mapResource(id)}
                        </option>
                      ))}
                    </select>
                  </label>
                )}
                {modifier.kind === "takeRate" ? (
                  <label>
                    Method
                    <select
                      aria-label={`${name}: Method`}
                      className={inputClass}
                      value={modifier.method ?? ""}
                      onChange={(event) => changeModifier(modifier.id, { method: event.target.value === "" ? null : (event.target.value as ExtractionMethod) })}>
                      <option value="">Every method</option>
                      {values.takeRates.map(({ method }) => (
                        <option key={method} value={method}>
                          {method}
                        </option>
                      ))}
                    </select>
                  </label>
                ) : (
                  <label>
                    Biome
                    <select
                      aria-label={`${name}: Biome`}
                      className={inputClass}
                      value={modifier.biome ?? ""}
                      onChange={(event) => changeModifier(modifier.id, { biome: event.target.value === "" ? null : (event.target.value as BiomeType) })}>
                      <option value="">Every Biome</option>
                      {values.biomes.map(({ biomeType }) => (
                        <option key={biomeType} value={biomeType}>
                          {names.biome(biomeType)}
                        </option>
                      ))}
                    </select>
                  </label>
                )}
                {flatLabel !== null && (
                  <label>
                    {flatLabel}
                    <NumberBox label={`${name}: ${flatLabel}`} value={modifier.flat} onChange={(flat) => changeModifier(modifier.id, { flat })} />
                  </label>
                )}
                <label>
                  {percentLabel}
                  <NumberBox label={`${name}: ${percentLabel}`} value={modifier.percent} onChange={(percent) => changeModifier(modifier.id, { percent })} />
                </label>
              </div>
              <Button
                variant="outline-secondary"
                aria-label={`Remove ${name}`}
                onClick={() => onModifiersChange(modifiers.filter((existing) => existing !== modifier))}>
                Remove
              </Button>
            </div>
          );
        })}

        <Button variant="outline-primary" onClick={addModifier}>
          Add a modifier
        </Button>
      </section>
    </div>
  );
}
