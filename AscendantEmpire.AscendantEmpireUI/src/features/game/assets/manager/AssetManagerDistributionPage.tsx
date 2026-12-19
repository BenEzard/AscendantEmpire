import { useState } from "react";
import { SliderGroup } from "../../../../components/ui/slider";
import { TabGroup } from "@/components/ui";
import type { PlayerAssetHistory } from "@/features/game/api/playerAssetHistoryApi";
import { AssetSlider, AssetSliderCollection } from "../slider";
import type { SliderSnapshot } from "../slider";
import type { AssetTickerData } from "../tickers/AssetTickerCollection";
import AssetManagerPageHeader from "./AssetManagerPageHeader";
import AssetHistoryChart, { type AssetHistoryLine } from "./AssetHistoryChart";
import AssetHistoryPlaceholder from "./AssetHistoryPlaceholder";

type DistributionTab = "allocation" | "stockpiles";

const HELD_LINES: AssetHistoryLine[] = [
  { dataKey: "grandTotal", name: "Total", colour: "#60a5fa" },
  { dataKey: "totalWithoutReserves", name: "Without Reserves", colour: "#fbbf24", isDashed: true },
];

interface AllocationProps {
  selectedTicker: AssetTickerData | null;
  assetsPerTurn: number;
  onSliderChange?: (sliders: SliderSnapshot[]) => void;
  onRemainderChange?: (sliderId: number | null) => void;
}

interface AssetManagerDistributionPageProps extends AllocationProps {
  /** Undefined until it has loaded. */
  history: PlayerAssetHistory | undefined;
  historyFailed: boolean;
  amountLastTurn: number;
  currentConsumption: number;
  maxConsumption: number;
}

export default function AssetManagerDistributionPage({
  selectedTicker,
  history,
  historyFailed,
  assetsPerTurn,
  amountLastTurn,
  currentConsumption,
  maxConsumption,
  onSliderChange,
  onRemainderChange,
}: AssetManagerDistributionPageProps) {
  const [activeTab, setActiveTab] = useState<DistributionTab>("allocation");

  return (
    <div className="flex flex-col gap-6 p-2">
      <AssetManagerPageHeader
        title={selectedTicker?.name}
        assetsPerTurn={assetsPerTurn}
        amountLastTurn={amountLastTurn}
        currentConsumption={currentConsumption}
        maxConsumption={maxConsumption}
      />
      <TabGroup
        label="Distribution"
        activeTab={activeTab}
        onTabChange={setActiveTab}
        tabs={[
          {
            key: "allocation",
            label: "Allocation",
            content: (
              <Allocation
                selectedTicker={selectedTicker}
                assetsPerTurn={assetsPerTurn}
                onSliderChange={onSliderChange}
                onRemainderChange={onRemainderChange}
              />
            ),
          },
          {
            key: "stockpiles",
            label: "Stockpiles",
            content:
              history == null ? (
                <AssetHistoryPlaceholder subject="stockpile data" hasSelectedAsset={selectedTicker != null} historyFailed={historyFailed} />
              ) : (
                <AssetHistoryChart title="Amount Held" rounds={history.rounds} lines={HELD_LINES} />
              ),
          },
        ]}
      />
    </div>
  );
}

/** Blank until an asset comes with sliders, which none does yet. */
function Allocation({ selectedTicker, assetsPerTurn, onSliderChange, onRemainderChange }: AllocationProps) {
  const distributionConfig = selectedTicker?.distributionConfig;

  if (distributionConfig == null) {
    return null;
  }

  return (
    <AssetSliderCollection
      key={selectedTicker?.id ?? "none"}
      assetsAddedPerTurn={assetsPerTurn}
      onChange={onSliderChange}
      onRemainderChange={onRemainderChange}>
      {distributionConfig.sliderGroups.map((group, groupIndex) => (
        <SliderGroup key={groupIndex}>
          {group.sliders.map((slider) => (
            <AssetSlider
              key={slider.id}
              id={slider.id}
              code={slider.code}
              icon={slider.icon}
              label={slider.label}
              initialValue={slider.initialValue}
              assetsAddedPerTurn={assetsPerTurn}
              maxConsumptionLimit={slider.maxConsumptionLimit}
              lockedState={slider.lockedState}
              canConsumeRemainder={slider.canConsumeRemainder}
              willConsumeRemainder={slider.willConsumeRemainder}
            />
          ))}
        </SliderGroup>
      ))}
    </AssetSliderCollection>
  );
}
