import type { NotificationItem } from "../../types";
import NotificationItemShell from "./NotificationItemShell";

interface Props {
  item: NotificationItem;
  onClickItem: (item: NotificationItem) => void;
}

/**
 * One line of the digest — what changed, in the sentence the server composed.
 *
 * Every informational group renders through this one component, because the category decides where a line sits rather than how it looks. The shell is what
 * drops the button for a line that goes nowhere.
 */
export default function InformationalItem({ item, onClickItem }: Props) {
  return (
    <NotificationItemShell item={item} onClickItem={onClickItem}>
      <div className="text-sm text-slate-900">{item.label}</div>
      {item.detail && <div className="text-xs text-slate-500">{item.detail}</div>}
    </NotificationItemShell>
  );
}
