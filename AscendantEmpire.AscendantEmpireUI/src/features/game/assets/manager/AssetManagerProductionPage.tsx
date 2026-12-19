import { useState } from "react";
import type { AssetTickerData } from "../tickers/AssetTickerCollection";
import type { PlayerAssetHistory } from "@/features/game/api/playerAssetHistoryApi";
import { formatResourceAmount } from "@/util/number";
import { DeltaIndicator, TabGroup } from "@/components/ui";
import AssetManagerPageHeader from "./AssetManagerPageHeader";
import AssetHistoryChart, { type AssetHistoryLine } from "./AssetHistoryChart";
import AssetHistoryPlaceholder from "./AssetHistoryPlaceholder";
import { describeSettlement, getLatestRounds } from "./assetHistory";

const TOP_SETTLEMENT_COUNT = 10;

type ProductionTab = "topSettlements" | "productionVsUsage" | "stockpiles";

const PRODUCTION_LINES: AssetHistoryLine[] = [
  { dataKey: "produced", name: "Production", colour: "#34d399" },
  { dataKey: "used", name: "Usage", colour: "#f87171", isDashed: true },
];

const HELD_LINES: AssetHistoryLine[] = [
  { dataKey: "grandTotal", name: "Total", colour: "#60a5fa" },
  { dataKey: "totalWithoutReserves", name: "Without Reserves", colour: "#fbbf24", isDashed: true },
];

interface AssetManagerProductionPageProps {
  selectedTicker: AssetTickerData | null;
  /** Undefined until it has loaded. */
  history: PlayerAssetHistory | undefined;
  historyFailed: boolean;
  assetsPerTurn: number;
  amountLastTurn: number;
  currentConsumption: number;
  maxConsumption: number;
}

export default function AssetManagerProductionPage({
  selectedTicker,
  history,
  historyFailed,
  assetsPerTurn,
  amountLastTurn,
  currentConsumption,
  maxConsumption,
}: AssetManagerProductionPageProps) {
  // Held here so the choice survives the tabs unmounting while another asset's history loads.
  const [activeTab, setActiveTab] = useState<ProductionTab>("topSettlements");

  return (
    <div className="flex flex-col gap-6 p-2">
      <AssetManagerPageHeader
        title={selectedTicker?.name}
        assetsPerTurn={assetsPerTurn}
        amountLastTurn={amountLastTurn}
        currentConsumption={currentConsumption}
        maxConsumption={maxConsumption}
      />
      {history == null ? (
        <AssetHistoryPlaceholder subject="production data" hasSelectedAsset={selectedTicker != null} historyFailed={historyFailed} />
      ) : (
        <TabGroup
          label="Production"
          activeTab={activeTab}
          onTabChange={setActiveTab}
          tabs={[
            { key: "topSettlements", label: `Top ${TOP_SETTLEMENT_COUNT}`, content: <TopProducingSettlements history={history} /> },
            {
              key: "productionVsUsage",
              label: "Production vs Usage",
              content: <AssetHistoryChart rounds={history.rounds} lines={PRODUCTION_LINES} />,
            },
            {
              key: "stockpiles",
              label: "Stockpiles",
              content: <AssetHistoryChart title="Amount Held" rounds={history.rounds} lines={HELD_LINES} />,
            },
          ]}
        />
      )}
    </div>
  );
}

/** The largest producers this round. The footer covers every settlement, so it can come to more than the rows above it. */
function TopProducingSettlements({ history }: { history: PlayerAssetHistory }) {
  const { thisRound, lastRound } = getLatestRounds(history);
  const producedThisRound = thisRound?.produced ?? 0;

  return (
    <section>
      <h3 className="text-sm font-medium text-slate-900 mb-2">Top Producing Settlements</h3>
      <div className="overflow-x-auto rounded-md border border-slate-200">
        <table className="min-w-full text-sm text-left">
          <thead className="bg-slate-50 text-xs text-slate-600">
            <tr>
              <th className="border-b border-slate-200 px-3 py-2 font-medium">Settlement</th>
              <th className="border-b border-slate-200 px-3 py-2 text-right font-medium">This Round</th>
              <th className="border-b border-slate-200 px-3 py-2 text-right font-medium">Lost</th>
              <th className="border-b border-slate-200 px-3 py-2 text-right font-medium">Change</th>
            </tr>
          </thead>
          <tbody>
            {history.settlements.length === 0 && (
              <tr>
                <td colSpan={4} className="px-3 py-2 text-slate-500">
                  None of your settlements produced this recently.
                </td>
              </tr>
            )}
            {history.settlements.slice(0, TOP_SETTLEMENT_COUNT).map((settlement) => (
              <tr key={settlement.settlementId} className="border-b border-slate-100">
                <td className="px-3 py-2">{describeSettlement(settlement)}</td>
                <td className="px-3 py-2 text-right">{formatResourceAmount(settlement.producedThisRound)}</td>
                <td className="px-3 py-2 text-right">{formatResourceAmount(settlement.lostThisRound)}</td>
                <td className="px-3 py-2 text-right">
                  <DeltaIndicator delta={settlement.producedThisRound - (settlement.producedLastRound ?? settlement.producedThisRound)} />
                </td>
              </tr>
            ))}
          </tbody>
          <tfoot className="border-t border-slate-200 bg-slate-50 text-xs font-medium text-slate-600">
            <tr>
              <td className="px-3 py-2">All Settlements</td>
              <td className="px-3 py-2 text-right">{formatResourceAmount(producedThisRound)}</td>
              <td className="px-3 py-2 text-right">{formatResourceAmount(thisRound?.lost ?? 0)}</td>
              <td className="px-3 py-2 text-right">
                <DeltaIndicator delta={producedThisRound - (lastRound?.produced ?? producedThisRound)} />
              </td>
            </tr>
          </tfoot>
        </table>
      </div>
    </section>
  );
}
