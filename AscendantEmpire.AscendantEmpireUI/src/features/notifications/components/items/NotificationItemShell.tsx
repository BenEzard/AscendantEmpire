import type { ReactNode } from "react";
import type { NotificationItem } from "../../types";

interface Props {
  item: NotificationItem;
  onClickItem: (item: NotificationItem) => void;
  children: ReactNode;
}

/** Whether pressing the item would do anything: pan to somewhere, or open something. */
function isActionable(item: NotificationItem): boolean {
  return item.location != null || (item.action != null && item.action.kind !== "none");
}

/**
 * The frame every notification item renders inside.
 *
 * An item that leads somewhere is a button; one that does not is a plain div, so the panel never offers a press that goes nowhere and a screen reader is not
 * told to activate a line that only reports.
 */
export default function NotificationItemShell({ item, onClickItem, children }: Props) {
  if (!isActionable(item)) {
    return <div className="w-full rounded-md px-2 py-1 text-left">{children}</div>;
  }

  return (
    <button type="button" className="w-full rounded-md px-2 py-1 text-left hover:bg-slate-50" onClick={() => onClickItem(item)}>
      {children}
    </button>
  );
}
