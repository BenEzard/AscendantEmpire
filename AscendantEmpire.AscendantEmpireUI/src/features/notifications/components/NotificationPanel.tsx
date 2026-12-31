import type { NotificationGroup, NotificationItem, NotificationGroupType } from "../types";
import NotificationGroupView from "./NotificationGroup";

export interface NotificationPanelProps {
  groups: NotificationGroup[];
  collapsedGroups: ReadonlySet<NotificationGroupType>;
  onToggleGroup: (groupType: NotificationGroupType) => void;
  onClickItem: (item: NotificationItem) => void;
}

/** What the side panel's Notifications tab holds. */
export default function NotificationPanel({ groups, collapsedGroups, onToggleGroup, onClickItem }: NotificationPanelProps) {
  return (
    <div className="flex flex-col gap-1 px-2 py-1">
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
  );
}
