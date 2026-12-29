import ForceHealthBar from "@/features/map/components/ForceHealthBar";
import type { NotificationItem } from "../../types";
import NotificationItemShell from "./NotificationItemShell";

interface Props {
  item: NotificationItem;
  onClickItem: (item: NotificationItem) => void;
}

/** A Force's line: its image with the health bar above it, as the campaign map draws it, then what the server said about it. Used by every group that lists Forces. */
export default function UnitNeedsOrdersItem({ item, onClickItem }: Props) {
  return (
    <NotificationItemShell item={item} onClickItem={onClickItem}>
      <div className="flex items-center gap-2">
        <div className="w-7 flex flex-col items-center gap-0.5 flex-none">
          {item.health ? (
            <ForceHealthBar healthy={item.health.healthy} injured={item.health.injured} initialStrength={item.health.initialStrength} />
          ) : null}
          <div className="w-7 h-7 flex items-center justify-center">
            {item.iconSrc && <img src={item.iconSrc} alt={item.iconAlt ?? ""} className="block w-7 h-7 object-contain" draggable={false} />}
          </div>
        </div>
        <div className="min-w-0">
          <div className="text-xs text-slate-900">{item.label}</div>
          {item.detail && <div className="text-[10px] text-slate-600">{item.detail}</div>}
        </div>
      </div>
    </NotificationItemShell>
  );
}
