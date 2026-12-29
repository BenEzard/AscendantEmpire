import { useCallback, useEffect, useMemo, useState } from "react";
import type { NotificationGroup, NotificationGroupType, NotificationItem } from "./types";
import { loadNotificationPanelPinned, saveNotificationPanelPinned } from "./storage/notificationPanelPinStorage";
import NotificationButton from "./components/NotificationButton";
import NotificationPanel from "./components/NotificationPanel";

export interface NotificationsDockProps {
  toolbarBottomPx: number;
  groups: NotificationGroup[];
  onClickItem: (item: NotificationItem) => void;
  /** Also told the panel is closed when the dock goes away. */
  onPanelOpenChange?: (open: boolean) => void;
}

/** The notifications button and the panel it opens, for whichever map is on screen. */
export default function NotificationsDock({ toolbarBottomPx, groups, onClickItem, onPanelOpenChange }: NotificationsDockProps) {
  const totalCount = useMemo(() => groups.reduce((sum, group) => sum + group.items.length, 0), [groups]);
  const [pinned, setPinned] = useState(loadNotificationPanelPinned);
  const [panelOpen, setPanelOpen] = useState(pinned);
  // Collapsed rather than expanded, so a group arriving while the panel is already open starts expanded like the rest.
  const [collapsedGroups, setCollapsedGroups] = useState<ReadonlySet<NotificationGroupType>>(() => new Set());

  const visible = totalCount > 0;
  const panelShown = panelOpen && visible;

  // An emptied panel goes back to its default, so a pinned one opens again with the next notification. Adjusted during render rather than in an effect.
  const [seenTotalCount, setSeenTotalCount] = useState(totalCount);
  if (totalCount !== seenTotalCount) {
    setSeenTotalCount(totalCount);
    if (totalCount === 0) {
      setPanelOpen(pinned);
    }
  }

  useEffect(() => {
    onPanelOpenChange?.(panelShown);

    return () => onPanelOpenChange?.(false);
  }, [panelShown, onPanelOpenChange]);

  const togglePanel = useCallback(() => setPanelOpen((v) => !v), []);
  const closePanel = useCallback(() => setPanelOpen(false), []);

  const togglePinned = useCallback(() => {
    setPinned(!pinned);
    saveNotificationPanelPinned(!pinned);
  }, [pinned]);

  const onToggleGroup = useCallback((groupType: NotificationGroupType) => {
    setCollapsedGroups((prev) => {
      const next = new Set(prev);
      if (next.has(groupType)) {
        next.delete(groupType);
      } else {
        next.add(groupType);
      }
      return next;
    });
  }, []);

  return (
    <>
      <NotificationButton visible={visible} count={totalCount} topPx={Math.round(toolbarBottomPx + 8)} onClick={togglePanel} />
      <NotificationPanel
        open={panelShown}
        pinned={pinned}
        topPx={Math.round(toolbarBottomPx)}
        groups={groups}
        collapsedGroups={collapsedGroups}
        onToggleGroup={onToggleGroup}
        onTogglePinned={togglePinned}
        onClose={closePanel}
        onClickItem={onClickItem}
      />
    </>
  );
}
