import { useMemo } from "react";
import { FaArrowRight, FaThumbtack } from "react-icons/fa6";
import type { NotificationGroup, NotificationItem, NotificationGroupType } from "../types";
import NotificationGroupView from "./NotificationGroup";

export interface NotificationPanelProps {
  open: boolean;
  /** Whether the panel opens by itself when there is something to show. */
  pinned: boolean;
  topPx: number;
  groups: NotificationGroup[];
  collapsedGroups: ReadonlySet<NotificationGroupType>;
  onToggleGroup: (groupType: NotificationGroupType) => void;
  onTogglePinned: () => void;
  onClose: () => void;
  onClickItem: (item: NotificationItem) => void;
}

export default function NotificationPanel({
  open,
  pinned,
  topPx,
  groups,
  collapsedGroups,
  onToggleGroup,
  onTogglePinned,
  onClose,
  onClickItem,
}: NotificationPanelProps) {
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
    <div
      style={panelStyle}
      className={[
        // The type scale the TileToolbar sets: slate-900 at the dock's tight leading, with every line below sized against it.
        "bg-white text-slate-900 text-xs leading-tight shadow-xl border-l border-slate-200",
        "flex flex-col",
        "transition-transform duration-200 ease-out",
        open ? "translate-x-0" : "translate-x-full pointer-events-none",
      ].join(" ")}
      aria-hidden={!open}>
      <div className="flex items-center justify-between gap-3 border-b border-slate-200 px-3 py-0.5">
        <div className="text-sm font-semibold">Notifications</div>
        <div className="flex items-center gap-1">
          <button
            type="button"
            className={["rounded-md px-2 py-1", pinned ? "bg-slate-200 text-slate-900 hover:bg-slate-300" : "text-slate-600 hover:bg-slate-100"].join(" ")}
            aria-label="Keep notifications open"
            aria-pressed={pinned}
            title={pinned ? "Stop opening notifications automatically" : "Open notifications automatically"}
            onClick={onTogglePinned}>
            <FaThumbtack className={pinned ? undefined : "rotate-45"} />
          </button>
          <button type="button" className="rounded-md px-2 py-1 text-slate-600 hover:bg-slate-100" aria-label="Close" onClick={onClose}>
            <FaArrowRight />
          </button>
        </div>
      </div>

      <div className="flex-1 overflow-y-auto px-2 py-1">
        <div className="flex flex-col gap-1">
          {groups.map((g) => (
            <NotificationGroupView
              key={g.type}
              group={g}
              expanded={!collapsedGroups.has(g.type)}
              onToggle={() => onToggleGroup(g.type)}
              onClickItem={onClickItem}
            />
          ))}
        </div>
      </div>
    </div>
  );
}
