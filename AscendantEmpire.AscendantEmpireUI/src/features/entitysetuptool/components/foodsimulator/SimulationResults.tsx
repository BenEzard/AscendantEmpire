import { Fragment } from "react";
import type { FoodSimulationComparison, FoodSimulationOutcome, FoodSimulationRound, FoodSimulationRun } from "../../api/foodSimulatorApi";
import SimulationChart from "./SimulationChart";

const OUTCOMES: Record<FoodSimulationOutcome, { hasSurvived: boolean; description: string }> = {
  VillageFinished: { hasSurvived: true, description: "The village was finished and still has people." },
  VillageNotFinished: { hasSurvived: true, description: "The Rounds ran out before the village was finished." },
  TooFewToFound: { hasSurvived: false, description: "Too few troops were left to found a village." },
  ConstructionAbandoned: { hasSurvived: false, description: "The Settler became too weak to finish the village and gave up on it." },
  Starved: { hasSurvived: false, description: "Everybody starved." },
};

const COLUMNS: { key: Exclude<keyof FoodSimulationRound, "roundNumber">; label: string }[] = [
  { key: "healthy", label: "Healthy" },
  { key: "injured", label: "Injured or sick" },
  { key: "deaths", label: "Deaths" },
  { key: "births", label: "Births" },
  { key: "healed", label: "Healed" },
  { key: "joined", label: "Joined" },
  { key: "foodEaten", label: "Food eaten" },
  { key: "foodProduced", label: "Food produced" },
  { key: "foodWasted", label: "Food wasted" },
  { key: "foodHeld", label: "Food held" },
  { key: "surplus", label: "Surplus" },
  { key: "spareWorkers", label: "Spare workers" },
  { key: "tilesWorked", label: "Tiles worked" },
  { key: "buildProgress", label: "Build points" },
];

function formatFigure(value: number | null | undefined): string {
  return value == null ? "–" : value.toLocaleString(undefined, { maximumFractionDigits: 1 });
}

const countPeople = (round: FoodSimulationRound) => round.healthy + round.injured;

function Headline({ name, run, startingTroops }: { name: string; run: FoodSimulationRun; startingTroops: number }) {
  const outcome = OUTCOMES[run.outcome];
  const lastRound = run.rounds.at(-1);

  return (
    <section aria-label={name} className="rounded border border-slate-200 bg-white p-3">
      <h3 className="text-sm font-semibold text-slate-900">{name}</h3>
      <dl className="mt-2 grid grid-cols-3 gap-2 text-sm">
        <div>
          <dt className="text-xs text-slate-600">Survived</dt>
          <dd className="text-lg font-semibold">{outcome.hasSurvived ? "Yes" : "No"}</dd>
        </div>
        <div>
          <dt className="text-xs text-slate-600">Village finished</dt>
          <dd className="text-lg font-semibold">{run.villageFinishedOnRound === null ? "Never" : `Round ${run.villageFinishedOnRound}`}</dd>
        </div>
        <div>
          <dt className="text-xs text-slate-600">Population at end</dt>
          {/* A run refused before its first Round has no rows, and nobody has died yet. */}
          <dd className="text-lg font-semibold">{formatFigure(lastRound === undefined ? startingTroops : countPeople(lastRound))}</dd>
        </div>
      </dl>
      <p className="mt-2 text-xs text-slate-600">
        {outcome.description}
        {!outcome.hasSurvived && lastRound !== undefined && ` The run ended after Round ${lastRound.roundNumber}.`}
      </p>
    </section>
  );
}

/** Both runs of one comparison: the headline, the charts, and every figure of every Round. */
export default function SimulationResults({ comparison, startingTroops }: { comparison: FoodSimulationComparison; startingTroops: number }) {
  const { current, trial } = comparison;
  const longest = current.rounds.length >= trial.rounds.length ? current.rounds : trial.rounds;
  const pairs = longest.map(({ roundNumber }, index) => ({ roundNumber, current: current.rounds.at(index), trial: trial.rounds.at(index) }));

  const buildPoints = (measure: (round: FoodSimulationRound) => number) =>
    pairs.map((pair) => ({
      roundNumber: pair.roundNumber,
      current: pair.current && measure(pair.current),
      trial: pair.trial && measure(pair.trial),
    }));

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-2 gap-3">
        <Headline name="Current values" run={current} startingTroops={startingTroops} />
        <Headline name="Trial values" run={trial} startingTroops={startingTroops} />
      </div>

      <div className="grid gap-3 xl:grid-cols-2">
        <SimulationChart title="Population at the end of each Round" points={buildPoints(countPeople)} />
        <SimulationChart title="Food held at the end of each Round (rations)" points={buildPoints((round) => round.foodHeld)} />
      </div>

      <div className="overflow-x-auto rounded border border-slate-200 bg-white">
        <table className="w-full text-right text-xs tabular-nums" aria-label="Every Round">
          <thead className="bg-slate-100 text-slate-700">
            <tr>
              <th scope="col" className="px-2 py-1.5 text-left">
                Round
              </th>
              <th scope="col" className="px-2 py-1.5 text-left">
                Values
              </th>
              {COLUMNS.map((column) => (
                <th key={column.key} scope="col" className="px-2 py-1.5">
                  {column.label}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {pairs.map((pair) => (
              <Fragment key={pair.roundNumber}>
                <tr className="border-t border-slate-300">
                  <th scope="row" rowSpan={2} className="px-2 py-1 text-left align-top">
                    {pair.roundNumber}
                  </th>
                  <td className="px-2 py-1 text-left">Current</td>
                  {COLUMNS.map((column) => (
                    <td key={column.key} className="px-2 py-1">
                      {formatFigure(pair.current?.[column.key])}
                    </td>
                  ))}
                </tr>
                <tr>
                  <td className="px-2 py-1 text-left">Trial</td>
                  {COLUMNS.map((column) => (
                    <td key={column.key} className={`px-2 py-1 ${pair.current?.[column.key] === pair.trial?.[column.key] ? "" : "bg-amber-100 font-medium"}`}>
                      {formatFigure(pair.trial?.[column.key])}
                    </td>
                  ))}
                </tr>
              </Fragment>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
