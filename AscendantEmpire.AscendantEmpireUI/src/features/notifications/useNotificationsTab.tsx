import { useCallback, useState } from "react";
import { FaRegEnvelope } from "react-icons/fa6";
import type { SidePanelTab } from "@/features/sidepanel/SidePanel";
import NotificationPanel from "./components/NotificationPanel";
import type { NotificationGroup, NotificationGroupType, NotificationItem } from "./types";

/** The side panel's Notifications tab. Its collapsed groups are held here because the panel unmounts a tab that isn't showing. */
export function useNotificationsTab(groups: NotificationGroup[], onClickItem: (item: NotificationItem) => void): SidePanelTab {
  // Collapsed rather than expanded, so a group arriving while the panel is already open starts expanded like the rest.
  const [collapsedGroups, setCollapsedGroups] = useState<ReadonlySet<NotificationGroupType>>(() => new Set());
  const count = groups.reduce((sum, group) => sum + group.items.length, 0);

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

  return {
    key: "notifications",
    label: "Notifications",
    icon: <FaRegEnvelope />,
    count,
    isAvailable: count > 0,
    content: <NotificationPanel groups={groups} collapsedGroups={collapsedGroups} onToggleGroup={onToggleGroup} onClickItem={onClickItem} />,
  };
}
