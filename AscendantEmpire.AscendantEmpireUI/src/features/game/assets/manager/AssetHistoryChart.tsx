import { LineChart, Line, XAxis, YAxis, CartesianGrid, Tooltip, Legend, ResponsiveContainer } from "recharts";
import type { PlayerAssetHistoryRound } from "@/features/game/api/playerAssetHistoryApi";
import { formatResourceAmount } from "@/util/number";

// The Science Advisor's table styles, as values because Recharts draws with attributes rather than classes: text-xs, slate-600, slate-900 and slate-200.
const LABEL_FONT_SIZE = 12;
const LABEL_COLOUR = "#475569";
const VALUE_COLOUR = "#0f172a";
const BORDER_COLOUR = "#e2e8f0";

// Darker than the table's borders, which all but vanish as thin chart lines on white.
const GRID_COLOUR = "#cbd5e1";
const AXIS_COLOUR = "#94a3b8";

const AXIS_TEXT = { fill: LABEL_COLOUR, fontSize: LABEL_FONT_SIZE };

type HistoryKey = Exclude<keyof PlayerAssetHistoryRound, "roundNumber">;

export type AssetHistoryLine<TKey extends string = HistoryKey> = {
  dataKey: TKey;
  name: string;
  colour: string;
  /** An SVG dash pattern. Solid when left out. */
  dashes?: string;
};

interface AssetHistoryChartProps<TKey extends string> {
  /** Left out where a tab already names the chart. */
  title?: string;
  rounds: ({ roundNumber: number } & Record<TKey, number>)[];
  lines: AssetHistoryLine<TKey>[];
  /** Turned off where something beside the chart already says which line is which. */
  showLegend?: boolean;
}

/** Asset figures over the recorded rounds. Every line shares one axis, so their heights can be compared. */
export default function AssetHistoryChart<TKey extends string = HistoryKey>({
  title,
  rounds,
  lines,
  showLegend = true,
}: AssetHistoryChartProps<TKey>) {
  return (
    <section>
      {title != null && <h3 className="text-sm font-medium text-slate-900 mb-2">{title}</h3>}
      <div className="h-56">
        <ResponsiveContainer width="100%" height="100%">
          <LineChart data={rounds} margin={{ top: 4, right: 56, left: 0, bottom: 0 }}>
            <CartesianGrid strokeDasharray="3 3" stroke={GRID_COLOUR} />
            <XAxis
              dataKey="roundNumber"
              stroke={AXIS_COLOUR}
              tick={AXIS_TEXT}
              label={{ value: "Round", position: "insideBottomRight", offset: -4, ...AXIS_TEXT }}
            />
            <YAxis stroke={AXIS_COLOUR} tick={AXIS_TEXT} width={48} tickFormatter={formatResourceAmount} allowDecimals={false} />
            <Tooltip
              contentStyle={{ backgroundColor: "#ffffff", border: `1px solid ${BORDER_COLOUR}`, borderRadius: 6, fontSize: LABEL_FONT_SIZE }}
              labelStyle={{ color: LABEL_COLOUR }}
              itemStyle={{ color: VALUE_COLOUR }}
              formatter={(value, name) => [Number(value).toLocaleString(), name]}
              labelFormatter={(label) => `Round ${label}`}
            />
            {showLegend && (
              <Legend
                wrapperStyle={{ fontSize: LABEL_FONT_SIZE, paddingTop: 6 }}
                formatter={(name) => <span style={{ color: LABEL_COLOUR }}>{name}</span>}
              />
            )}
            {lines.map((line) => (
              <Line
                key={line.dataKey}
                type="linear"
                dataKey={line.dataKey}
                name={line.name}
                stroke={line.colour}
                strokeWidth={2}
                strokeDasharray={line.dashes}
                dot={{ r: 3, fill: line.colour }}
                activeDot={{ r: 5 }}
              />
            ))}
          </LineChart>
        </ResponsiveContainer>
      </div>
    </section>
  );
}
