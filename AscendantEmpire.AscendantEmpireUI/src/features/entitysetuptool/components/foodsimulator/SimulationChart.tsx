import { CartesianGrid, Legend, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { formatResourceAmount } from "@/util/number";

const LABEL_COLOUR = "#475569";
const AXIS_COLOUR = "#94a3b8";
const AXIS_TEXT = { fill: LABEL_COLOUR, fontSize: 12 };

const LINES = [
  { key: "current", name: "Current values", colour: "#257de0", dashes: undefined },
  { key: "trial", name: "Trial values", colour: "#f47230", dashes: "5 3" },
] as const;

interface SimulationChartProps {
  title: string;
  /** A run that ended early has no figure from then on, so its line stops. */
  points: { roundNumber: number; current?: number; trial?: number }[];
}

/** One figure over the Rounds, in both runs. */
export default function SimulationChart({ title, points }: SimulationChartProps) {
  return (
    <section className="rounded border border-slate-200 bg-white p-3">
      <h3 className="mb-2 text-sm font-medium text-slate-900">{title}</h3>
      <div className="h-56">
        <ResponsiveContainer width="100%" height="100%">
          <LineChart data={points} margin={{ top: 4, right: 16, left: 0, bottom: 12 }}>
            <CartesianGrid vertical={false} stroke="#e2e8f0" />
            <XAxis
              dataKey="roundNumber"
              stroke={AXIS_COLOUR}
              tick={AXIS_TEXT}
              label={{ value: "Round", position: "insideBottom", offset: -8, ...AXIS_TEXT }}
            />
            <YAxis stroke={AXIS_COLOUR} tick={AXIS_TEXT} width={48} tickFormatter={formatResourceAmount} />
            <Tooltip
              contentStyle={{ border: "1px solid #e2e8f0", borderRadius: 6, fontSize: 12 }}
              labelStyle={{ color: LABEL_COLOUR }}
              itemStyle={{ color: "#0f172a" }}
              formatter={(value, name) => [Number(value).toLocaleString(undefined, { maximumFractionDigits: 1 }), name]}
              labelFormatter={(label) => `Round ${label}`}
            />
            <Legend verticalAlign="top" wrapperStyle={{ fontSize: 12 }} formatter={(name) => <span style={{ color: LABEL_COLOUR }}>{name}</span>} />
            {LINES.map((line) => (
              <Line
                key={line.key}
                type="linear"
                dataKey={line.key}
                name={line.name}
                stroke={line.colour}
                strokeWidth={2}
                strokeDasharray={line.dashes}
                // A lone Round draws no line, so it needs its dot.
                dot={points.length === 1 ? { r: 4, fill: line.colour } : false}
                activeDot={{ r: 5 }}
                isAnimationActive={false}
              />
            ))}
          </LineChart>
        </ResponsiveContainer>
      </div>
    </section>
  );
}
