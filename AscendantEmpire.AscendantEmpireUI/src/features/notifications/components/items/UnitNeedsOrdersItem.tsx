import ForceHealthBar from "@/features/map/components/ForceHealthBar";
import type { NotificationItem } from "../../types";
import NotificationItemShell from "./NotificationItemShell";

interface Props {
  item: NotificationItem;
  onClickItem: (item: NotificationItem) => void;
}

/** A Force's line: its image with the health bar above it, as the campaign map draws it, then what the server said about it. Used for Forces needing orders and Forces in peril alike. */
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
        <div className="min-w-0 text-xs text-slate-900">{item.label}</div>
      </div>
    </NotificationItemShell>
  );
}
