import type { ReactNode } from "react";
import { FaExclamation } from "react-icons/fa6";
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
 * told to activate a line that only reports. A high-priority item carries an exclamation at its far left, whatever kind it is.
 */
export default function NotificationItemShell({ item, onClickItem, children }: Props) {
  const content = (
    <div className="flex items-center gap-0.5">
      {item.isHighPriority ? <FaExclamation className="flex-none text-sm text-red-600" role="img" aria-label="High priority" /> : null}
      <div className="min-w-0 flex-1">{children}</div>
    </div>
  );

  // The exclamation sits in the left padding, so it costs the line almost no width.
  const padding = item.isHighPriority ? "pl-0.5 pr-2 py-1" : "px-2 py-1";

  if (!isActionable(item)) {
    return <div className={`w-full rounded-md ${padding} text-left`}>{content}</div>;
  }

  return (
    <button type="button" className={`w-full rounded-md ${padding} text-left hover:bg-slate-50`} onClick={() => onClickItem(item)}>
      {content}
    </button>
  );
}
