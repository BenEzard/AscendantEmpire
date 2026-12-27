import { useCallback, useEffect, useMemo, useState } from "react";
import type { NotificationGroupType, NotificationItem } from "./types";
import { useNotifications } from "./useNotifications";
import { loadNotificationPanelPinned, saveNotificationPanelPinned } from "./storage/notificationPanelPinStorage";
import NotificationButton from "./components/NotificationButton";
import NotificationPanel from "./components/NotificationPanel";

export interface NotificationsHostProps {
  toolbarBottomPx: number;
  onPanTo: (x: number, y: number) => void;
  onOpenDialog: (dialog: "unit-orders" | "trade" | "city" | "research", payload?: unknown) => void;
  onSelectForce: (x: number, y: number, forceId: number, recordTypeId: number) => void;
  onOpenIntroduction: (playerId: number) => void;
  onPanelOpenChange?: (open: boolean) => void;
}

export default function NotificationsHost({ toolbarBottomPx, onPanTo, onOpenDialog, onSelectForce, onOpenIntroduction, onPanelOpenChange }: NotificationsHostProps) {
  const { groups, totalCount } = useNotifications();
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
      if (next.has(groupType)) next.delete(groupType);
      else next.add(groupType);
      return next;
    });
  }, []);

  const topForButton = useMemo(() => Math.round(toolbarBottomPx + 8), [toolbarBottomPx]);
  const topForPanel = useMemo(() => Math.round(toolbarBottomPx), [toolbarBottomPx]);

  const onClickItem = useCallback(
    (item: NotificationItem) => {
      if (item.location) onPanTo(item.location.x, item.location.y);
      if (item.action?.kind === "open-dialog") onOpenDialog(item.action.dialog, item.action.payload);
      if (item.action?.kind === "select-force" && item.location) onSelectForce(item.location.x, item.location.y, item.action.forceId, item.action.recordTypeId);
      if (item.action?.kind === "open-introduction") onOpenIntroduction(item.action.playerId);
    },
    [onOpenDialog, onOpenIntroduction, onPanTo, onSelectForce],
  );

  return (
    <>
      <NotificationButton visible={visible} count={totalCount} topPx={topForButton} onClick={togglePanel} />
      <NotificationPanel
        open={panelShown}
        pinned={pinned}
        topPx={topForPanel}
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
