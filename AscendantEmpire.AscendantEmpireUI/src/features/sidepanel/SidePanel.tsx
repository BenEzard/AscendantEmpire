import { useCallback, useEffect, useMemo, useState, type ReactNode } from "react";
import { FaArrowRight, FaThumbtack } from "react-icons/fa6";
import { TabGroup } from "@/components/ui";
import SidePanelButton from "./SidePanelButton";
import { loadSidePanelPinned, saveSidePanelPinned } from "./storage/sidePanelPinStorage";

export interface SidePanelTab {
  key: string;
  label: string;
  /** Drawn on the button that opens the panel at this tab. */
  icon: ReactNode;
  /** Shown as a badge on that button. */
  count?: number;
  /** Whether there is anything to show. The tab is left out otherwise, and the whole panel with it when no tab has anything. */
  isAvailable: boolean;
  /** Whether the panel opens at this tab when it gains something to show, pinned or not. */
  opensPanel?: boolean;
  content: ReactNode;
}

export interface SidePanelProps {
  toolbarBottomPx: number;
  /** In display order. The closed panel's button opens the first available one. */
  tabs: SidePanelTab[];
  /** The tab to open the panel at. A new object opens it again. */
  openRequest?: { key: string } | null;
  /** Also told the panel is closed when it goes away. */
  onOpenChange?: (open: boolean) => void;
}

/** The pinnable panel at the right of whichever map is on screen, and the button that opens it. */
export default function SidePanel({ toolbarBottomPx, tabs, openRequest, onOpenChange }: SidePanelProps) {
  const [pinned, setPinned] = useState(loadSidePanelPinned);
  /** Kept while its tab is unavailable, so the player returns to it. */
  const [chosenKey, setChosenKey] = useState(() => tabs.find((tab) => tab.isAvailable && tab.opensPanel)?.key ?? null);
  const [panelOpen, setPanelOpen] = useState(pinned || chosenKey != null);

  const openAt = (key: string) => {
    setChosenKey(key);
    setPanelOpen(true);
  };

  const availableTabs = tabs.filter((tab) => tab.isAvailable);
  const firstTab = availableTabs.at(0);
  const activeTab = availableTabs.find((tab) => tab.key === chosenKey) ?? firstTab;
  const panelShown = panelOpen && activeTab != null;

  // A pinned panel the player closed opens again at the next tab to gain something. Adjusted during render rather than in an effect.
  const availableKeys = availableTabs.map((tab) => tab.key);
  const [seenKeys, setSeenKeys] = useState(availableKeys);
  if (availableKeys.join() !== seenKeys.join()) {
    setSeenKeys(availableKeys);
    const arrivedTabs = availableTabs.filter((tab) => !seenKeys.includes(tab.key));
    const openingTab = arrivedTabs.find((tab) => tab.opensPanel) ?? (pinned && !panelOpen ? arrivedTabs.at(0) : undefined);

    if (availableKeys.length === 0) {
      setPanelOpen(pinned);
    } else if (openingTab) {
      openAt(openingTab.key);
    }
  }

  const [seenRequest, setSeenRequest] = useState(openRequest);
  if (openRequest !== seenRequest) {
    setSeenRequest(openRequest);

    if (openRequest) {
      openAt(openRequest.key);
    }
  }

  useEffect(() => {
    onOpenChange?.(panelShown);

    return () => onOpenChange?.(false);
  }, [panelShown, onOpenChange]);

  const togglePinned = useCallback(() => {
    setPinned(!pinned);
    saveSidePanelPinned(!pinned);
  }, [pinned]);

  const topPx = Math.round(toolbarBottomPx);
  const panelStyle = useMemo(
    () => ({
      position: "fixed" as const,
      top: topPx,
      right: 0,
      height: `calc(100vh - ${topPx}px)`,
      width: "20vw",
      zIndex: "var(--z-hud)",
    }),
    [topPx],
  );

  return (
    <>
      {firstTab && (
        <SidePanelButton
          label={firstTab.label}
          icon={firstTab.icon}
          count={firstTab.count}
          topPx={Math.round(toolbarBottomPx + 8)}
          onClick={() => openAt(firstTab.key)}
        />
      )}
      <div
        style={panelStyle}
        className={[
          // The type scale the TileToolbar sets: slate-900 at the dock's tight leading, with every line below sized against it.
          "bg-white text-slate-900 text-xs leading-tight shadow-xl border-l border-slate-200",
          "flex flex-col",
          "transition-transform duration-200 ease-out",
          panelShown ? "translate-x-0" : "translate-x-full pointer-events-none",
        ].join(" ")}
        aria-hidden={!panelShown}>
        <div className="flex items-center justify-end gap-1 border-b border-slate-200 bg-slate-100 px-3 py-0.5">
          <button
            type="button"
            className={["rounded-md px-2 py-1", pinned ? "bg-slate-200 text-slate-900 hover:bg-slate-300" : "text-slate-600 hover:bg-slate-200"].join(" ")}
            aria-label="Keep side panel open"
            aria-pressed={pinned}
            title={pinned ? "Stop opening the side panel automatically" : "Open the side panel automatically"}
            onClick={togglePinned}>
            <FaThumbtack className={pinned ? undefined : "rotate-45"} />
          </button>
          <button type="button" className="rounded-md px-2 py-1 text-slate-600 hover:bg-slate-200" aria-label="Close" onClick={() => setPanelOpen(false)}>
            <FaArrowRight />
          </button>
        </div>

        <div className="min-h-0 flex-1">
          {activeTab && <TabGroup label="Side panel" orientation="vertical" tabs={availableTabs} activeTab={activeTab.key} onTabChange={setChosenKey} />}
        </div>
      </div>
    </>
  );
}
