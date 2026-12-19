import { Button, PagedDialog } from "@/components/ui";
import type { SelectionOption } from "@/components/ui";
import { useCallback, useEffect, useMemo, useRef } from "react";
import type { AssetTickerData } from "../tickers/AssetTickerCollection";
import type { SliderSnapshot } from "../slider";
import AssetManagerGeneralPage from "./AssetManagerGeneralPage";
import AssetManagerProductionPage from "./AssetManagerProductionPage";
import AssetManagerDistributionPage from "./AssetManagerDistributionPage";
import AssetManagerTradePage from "./AssetManagerTradePage";
import { usePlayerAssetHistoryQuery } from "../../hooks/usePlayerAssetHistory";
import { getLatestRounds } from "./assetHistory";

/** Fits a full table of top settlements, less where the window is too short for that and the dialog's title and footer. */
const CONTENT_HEIGHT = "min(620px, calc(100vh - 12rem))";

interface AssetManagerDialogProps {
  /** Only scopes the history query's cache, as `playerId` does: the request takes both from the game token. */
  gameId: number | undefined;
  playerId: number | undefined;
  tickers: AssetTickerData[];
  selectedAssetId: string | null;
  onSelectAsset: (id: string | null) => void;
  show: boolean;
  onClose: () => void;
  onCommit?: (changes: Record<string, SliderSnapshot[]>, tradePartners: Record<string, SelectionOption[]>) => void;
}

export default function AssetManagerDialog({
  gameId,
  playerId,
  tickers,
  selectedAssetId,
  onSelectAsset,
  show,
  onClose,
  onCommit,
}: AssetManagerDialogProps) {
  // Accumulates slider snapshots per asset ID across the lifetime of one dialog session.
  // Stored in a ref so slider drags don't trigger re-renders.
  const sliderChangesRef = useRef<Record<string, SliderSnapshot[]>>({});
  const remainderChangesRef = useRef<Record<string, number | null>>({});
  const tradePartnersRef = useRef<Record<string, SelectionOption[]>>({});

  // Reset accumulated changes whenever the dialog opens.
  useEffect(() => {
    if (show) {
      sliderChangesRef.current = {};
      remainderChangesRef.current = {};
      tradePartnersRef.current = {};
    }
  }, [show]);

  const handleSliderChange = useCallback(
    (sliders: SliderSnapshot[]) => {
      if (!selectedAssetId) return;
      sliderChangesRef.current = { ...sliderChangesRef.current, [selectedAssetId]: sliders };
    },
    [selectedAssetId],
  );

  const handleRemainderChange = useCallback(
    (sliderId: number | null) => {
      if (!selectedAssetId) return;
      remainderChangesRef.current = { ...remainderChangesRef.current, [selectedAssetId]: sliderId };
    },
    [selectedAssetId],
  );

  const handleTradePartnersChange = useCallback(
    (partners: SelectionOption[]) => {
      if (!selectedAssetId) return;
      tradePartnersRef.current = { ...tradePartnersRef.current, [selectedAssetId]: partners };
    },
    [selectedAssetId],
  );

  const logChanges = useCallback(() => {
    const changedIds = Object.keys(sliderChangesRef.current);
    const tradeChangedIds = Object.keys(tradePartnersRef.current);
    if (changedIds.length === 0 && tradeChangedIds.length === 0) {
      console.log("[AssetManager] No changes recorded.");
      return;
    }
    console.group("[AssetManager] Changes on close:");
    for (const assetId of changedIds) {
      const ticker = tickers.find((t) => t.code === assetId);
      console.group(ticker?.name ?? assetId);
      console.log("Sliders:", sliderChangesRef.current[assetId]);
      const remainder = remainderChangesRef.current[assetId];
      if (remainder !== undefined) console.log("Remainder slider ID:", remainder);
      console.groupEnd();
    }
    for (const assetId of tradeChangedIds) {
      if (changedIds.includes(assetId)) continue; // already logged above
      const ticker = tickers.find((t) => t.code === assetId);
      console.group(ticker?.name ?? assetId);
      console.log("Trade partners:", tradePartnersRef.current[assetId]);
      console.groupEnd();
    }
    if (tradeChangedIds.length > 0) {
      console.log("Trade partners (all):", tradePartnersRef.current);
    }
    console.groupEnd();
  }, [tickers]);

  const handleClose = useCallback(() => {
    logChanges();
    onClose();
  }, [logChanges, onClose]);

  const handleApply = useCallback(() => {
    logChanges();
    onCommit?.(sliderChangesRef.current, tradePartnersRef.current);
    onClose();
  }, [logChanges, onCommit, onClose]);

  const orderedTickers = useMemo(() => tickers.slice().sort((a, b) => a.name.localeCompare(b.name)), [tickers]);

  const selectedTicker = tickers.find((t) => t.code === selectedAssetId) ?? null;

  const { data: history, isError: historyFailed } = usePlayerAssetHistoryQuery(gameId, playerId, selectedTicker?.id, show);
  const { thisRound, lastRound } = getLatestRounds(history);
  const assetsPerTurn = thisRound?.added ?? selectedTicker?.amountAddedPerTurn ?? 0;

  // With no last round to compare against, the header shows no change rather than a rise from nothing.
  const amountLastTurn = lastRound?.added ?? assetsPerTurn;

  const titleNode = (
    <div className="flex items-center gap-3">
      <span>Resource Manager</span>
      <select
        className="w-56 rounded-md border border-slate-300 px-2 py-1 text-sm font-normal"
        value={selectedTicker?.code ?? ""}
        onChange={(e) => {
          const raw = e.target.value;
          onSelectAsset(raw === "" ? null : raw);
        }}>
        {/* Only ever on screen when a refetch has taken the selected asset out of the tree: a select whose value matches no option renders blank. */}
        {selectedTicker == null && <option value="">— Select —</option>}
        {orderedTickers.map((t) => (
          <option key={t.code} value={t.code}>
            {t.name}
          </option>
        ))}
      </select>
    </div>
  );

  return (
    <PagedDialog
      open={show}
      title={titleNode}
      size="lg"
      height={CONTENT_HEIGHT}
      panelClassName="thick-border-modal"
      onCancel={handleClose}
      onCommit={onCommit ? handleApply : undefined}
      footer={
        <>
          {onCommit && (
            <Button variant="primary" onClick={handleApply}>
              Apply
            </Button>
          )}
          <Button variant="secondary" onClick={handleClose}>
            Close
          </Button>
        </>
      }
      sections={[
        {
          key: "general",
          label: "General",
          content: <AssetManagerGeneralPage selectedTicker={selectedTicker} />,
        },
        {
          key: "production",
          label: "Production",
          content: (
            <AssetManagerProductionPage
              selectedTicker={selectedTicker}
              history={history}
              historyFailed={historyFailed}
              assetsPerTurn={assetsPerTurn}
              amountLastTurn={amountLastTurn}
              currentConsumption={0}
              maxConsumption={0}
            />
          ),
        },
        {
          key: "distribution",
          label: "Distribution",
          content: (
            <AssetManagerDistributionPage
              selectedTicker={selectedTicker}
              history={history}
              historyFailed={historyFailed}
              assetsPerTurn={assetsPerTurn}
              amountLastTurn={amountLastTurn}
              currentConsumption={0}
              maxConsumption={0}
              onSliderChange={handleSliderChange}
              onRemainderChange={handleRemainderChange}
            />
          ),
        },
        {
          key: "trade",
          label: "Trade",
          content: (
            <AssetManagerTradePage
              selectedTicker={selectedTicker}
              assetsPerTurn={assetsPerTurn}
              amountLastTurn={amountLastTurn}
              currentConsumption={0}
              maxConsumption={0}
              onTradePartnersChange={handleTradePartnersChange}
            />
          ),
        },
      ]}
    />
  );
}
