import type { NotificationItem } from "../../types";
import InformationalItem from "./InformationalItem";
import NotificationItemShell from "./NotificationItemShell";

interface Props {
  item: NotificationItem;
  onClickItem: (item: NotificationItem) => void;
}

/**
 * An item in the Research group: the outstanding project choice, or a line of technology news.
 *
 * Only the choice opens the Science Advisor, so that action is what tells the two apart; news renders as any other informational line.
 */
export default function ResearchSelectionItem({ item, onClickItem }: Props) {
  if (item.action?.kind !== "open-dialog") {
    return <InformationalItem item={item} onClickItem={onClickItem} />;
  }

  return (
    <NotificationItemShell item={item} onClickItem={onClickItem}>
      <div className="flex items-center gap-2">
        <div className="w-7 h-7 flex items-center justify-center flex-none">
          {item.iconSrc && <img src={item.iconSrc} alt={item.iconAlt ?? ""} className="block w-7 h-7 object-contain" draggable={false} />}
        </div>
        <div className="min-w-0 flex-1">
          <div className="text-xs text-slate-900">{item.label}</div>
          <div className="text-[10px] font-semibold text-sky-600">Select Project</div>
        </div>
      </div>
    </NotificationItemShell>
  );
}
