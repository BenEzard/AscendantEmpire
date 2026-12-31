import { CollapsibleSection } from "@/components/ui";
import AssetTicker from "@/features/game/assets/tickers/AssetTicker";
import type { SettlementHolding } from "@/features/settlements/api/settlementStockpileApi";
import { useSettlementStockpileQuery } from "@/features/settlements/hooks/useSettlementStockpile";
import { formatNumberWithCommas } from "@/util/number";

import AssetInputsGraph from "./AssetInputsGraph";
import { compareAssetNames } from "./compareAssetNames";

export interface StockpilePageProps {
  gameId: number | undefined;
  playerId: number | undefined;
  settlementId: number | null;
}

/**
 * The Settlement Manager's Stockpile page: the settlement's storage buildings, then the assets held in its own bank, then what it has harvested each round.
 *
 * <remarks>
 * Only this settlement's bank, not the road network it can draw on. The assets are one grid ordered by name, and display-only: no click handler is passed,
 * so the tickers render as plain figures.
 * </remarks>
 */
export default function StockpilePage({ gameId, playerId, settlementId }: StockpilePageProps) {
  const enabled = gameId != null && playerId != null && settlementId != null;
  const { data, isError } = useSettlementStockpileQuery(gameId, playerId, settlementId, enabled);

  return (
    <div className="flex h-full flex-col overflow-auto [&>section+section]:border-t-0">
      <CollapsibleSection title="Storage Buildings">
        <p className="p-4 text-center text-sm text-slate-500">Nothing to show here yet.</p>
      </CollapsibleSection>
      <CollapsibleSection title="Assets">
        <AssetsContent enabled={enabled} isError={isError} holdings={data} />
      </CollapsibleSection>
      <CollapsibleSection title="Asset Gathering per Turn">
        {/* Keyed so one settlement's switched-on assets never carry over to the next. */}
        <AssetInputsGraph key={settlementId} gameId={gameId} playerId={playerId} settlementId={settlementId} />
      </CollapsibleSection>
    </div>
  );
}

function AssetsContent({ enabled, isError, holdings }: { enabled: boolean; isError: boolean; holdings: SettlementHolding[] | undefined }) {
  if (!enabled) {
    return <SectionMessage>No settlement is selected.</SectionMessage>;
  }

  if (isError) {
    return <SectionMessage>The settlement's assets could not be loaded.</SectionMessage>;
  }

  if (holdings == null) {
    return <SectionMessage>Loading assets…</SectionMessage>;
  }

  if (holdings.length === 0) {
    return <SectionMessage>This settlement holds no assets.</SectionMessage>;
  }

  const sortedHoldings = [...holdings].sort(compareAssetNames);

  return (
    <div className="flex flex-wrap gap-1">
      {sortedHoldings.map((holding) => (
        <AssetTicker
          key={holding.assetCode}
          name={holding.displayName}
          iconPath={holding.iconPath}
          amount={holding.quantity}
          tooltip={`${holding.displayName}: ${formatNumberWithCommas(holding.quantity)}`}
          // Trade and reserve are player-level, so a single settlement's bank has nothing to say about either.
          showTradeIndicators={false}
          showReserveIndicator={false}
          grade={holding.assetGrade}
        />
      ))}
    </div>
  );
}

function SectionMessage({ children }: { children: string }) {
  return <p className="p-4 text-center text-sm text-slate-500">{children}</p>;
}
