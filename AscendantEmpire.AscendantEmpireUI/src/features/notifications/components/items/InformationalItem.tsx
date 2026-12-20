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
      <div className="flex items-center gap-2">
        {item.iconSrc && <img src={item.iconSrc} alt={item.iconAlt ?? ""} className="block h-12 w-auto flex-none rounded" draggable={false} />}
        <div className="min-w-0">
          <div className="text-xs text-slate-900">{item.label}</div>
          {item.detail && <div className="text-[10px] text-slate-600">{item.detail}</div>}
        </div>
      </div>
    </NotificationItemShell>
  );
}
