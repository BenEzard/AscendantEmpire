import { useState } from "react";
import AssetIconImage from "@/components/assets/AssetIconImage";
import { Button } from "@/components/ui";
import AssetHistoryChart, { type AssetHistoryLine } from "@/features/game/assets/manager/AssetHistoryChart";
import type { SettlementAssetInput, SettlementAssetInputs } from "@/features/settlements/api/settlementAssetInputsApi";
import { useSettlementAssetInputsQuery } from "@/features/settlements/hooks/useSettlementAssetInputs";

import { compareAssetNames } from "./compareAssetNames";

/** More lines than this at once are hard to read, so the rest start switched off. */
const DEFAULT_VISIBLE_COUNT = 5;

// Ordered so that neighbours stay distinct to a colour-blind reader. Past the last colour the hues repeat with the next dash pattern.
const LINE_COLOURS = ["#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17", "#6a4ce2", "#ec4647"];
const LINE_DASHES = [undefined, "6 3", "2 2"];

interface AssetInputsGraphProps {
  gameId: number | undefined;
  playerId: number | undefined;
  settlementId: number | null;
}

type InputLine = AssetHistoryLine<string> & {
  asset: SettlementAssetInput;
  isVisible: boolean;
};

/** What the settlement has harvested into store each round, one line per asset, beside a pane that switches each line on or off. */
export default function AssetInputsGraph({ gameId, playerId, settlementId }: AssetInputsGraphProps) {
  const { data: inputs, isError } = useSettlementAssetInputsQuery(gameId, playerId, settlementId);
  // Only what the player has switched, so an asset that appears later still gets its default.
  const [visibilityByAssetId, setVisibilityByAssetId] = useState<Record<number, boolean>>({});

  if (gameId == null || playerId == null || settlementId == null) {
    return <GraphMessage>There is no settlement to graph.</GraphMessage>;
  }

  if (isError) {
    return <GraphMessage>The settlement's inputs could not be loaded.</GraphMessage>;
  }

  if (inputs == null) {
    return <GraphMessage>Loading inputs…</GraphMessage>;
  }

  if (inputs.assets.length === 0) {
    return <GraphMessage>This settlement has not stored any harvest in recent rounds.</GraphMessage>;
  }

  // Largest total first, as the API sends them, so the largest start on and take the most distinct colours.
  const lines = inputs.assets.map((asset, index) => toLine(asset, index, visibilityByAssetId[asset.assetId] ?? index < DEFAULT_VISIBLE_COUNT));
  const paneLines = [...lines].sort((left, right) => compareAssetNames(left.asset, right.asset));

  function toggle(line: InputLine) {
    setVisibilityByAssetId((current) => ({ ...current, [line.asset.assetId]: !line.isVisible }));
  }

  function selectNone() {
    setVisibilityByAssetId(Object.fromEntries(lines.map((line) => [line.asset.assetId, false])));
  }

  return (
    <div className="flex gap-3">
      <div className="min-w-0 flex-1">
        <AssetHistoryChart rounds={toChartRounds(inputs)} lines={lines.filter((line) => line.isVisible)} showLegend={false} />
      </div>
      <div className="flex h-56 w-52 shrink-0 flex-col gap-1">
        <Button variant="outline-secondary" className="self-end !px-2 !py-0.5 !text-xs" disabled={lines.every((line) => !line.isVisible)} onClick={selectNone}>
          Select None
        </Button>
        <ul aria-label="Assets shown on the graph" className="min-h-0 flex-1 space-y-0.5 overflow-y-auto">
          {paneLines.map((line) => (
            <li key={line.dataKey}>
              <button
                type="button"
                aria-pressed={line.isVisible}
                onClick={() => toggle(line)}
                className={`flex w-full items-center gap-2 rounded px-1.5 py-1 text-left text-xs hover:bg-slate-100 ${line.isVisible ? "text-slate-900" : "text-slate-500"}`}>
                <svg aria-hidden width={20} height={8} className="shrink-0">
                  {line.isVisible && <line x1={0} y1={4} x2={20} y2={4} stroke={line.colour} strokeWidth={3} strokeDasharray={line.dashes} />}
                </svg>
                <AssetIconImage iconPath={line.asset.iconPath} size={16} />
                <span className="min-w-0 flex-1 truncate">{line.name}</span>
              </button>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}

function toLine(asset: SettlementAssetInput, index: number, isVisible: boolean): InputLine {
  return {
    asset,
    dataKey: String(asset.assetId),
    // Every grade of a graded asset shares one name.
    name: asset.assetGrade === "None" ? asset.displayName : `${asset.displayName} (${asset.assetGrade})`,
    colour: LINE_COLOURS[index % LINE_COLOURS.length],
    dashes: LINE_DASHES[Math.floor(index / LINE_COLOURS.length) % LINE_DASHES.length],
    isVisible,
  };
}

function toChartRounds({ roundNumbers, assets }: SettlementAssetInputs): ({ roundNumber: number } & Record<string, number>)[] {
  return roundNumbers.map((roundNumber, index) => ({
    ...Object.fromEntries(assets.map((asset) => [String(asset.assetId), asset.quantities[index]])),
    roundNumber,
  }));
}

function GraphMessage({ children }: { children: string }) {
  return <p className="p-4 text-center text-sm text-slate-500">{children}</p>;
}
