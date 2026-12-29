import { useMemo } from "react";
import type { ComponentType } from "react";
import type { NotificationGroup, NotificationGroupType, NotificationItem } from "../types";
import { FaChevronDown, FaChevronRight } from "react-icons/fa6";
import UnitNeedsOrdersItem from "./items/UnitNeedsOrdersItem";
import CityUnderSiegeItem from "./items/CityUnderSiegeItem";
import TradeOpportunityItem from "./items/TradeOpportunityItem";
import ResearchSelectionItem from "./items/ResearchSelectionItem";
import SightingReportItem from "./items/SightingReportItem";
import InformationalItem from "./items/InformationalItem";

interface NotificationItemProps {
  item: NotificationItem;
  onClickItem: (item: NotificationItem) => void;
}

const itemComponentMap: Record<NotificationGroupType, ComponentType<NotificationItemProps>> = {
  "force-in-peril": UnitNeedsOrdersItem,
  "force-to-deploy": UnitNeedsOrdersItem,
  "unit-needs-orders": UnitNeedsOrdersItem,
  "force-has-orders": UnitNeedsOrdersItem,
  "battles": InformationalItem,
  "sighting-reports": SightingReportItem,
  "city-under-siege": CityUnderSiegeItem,
  "trade-opportunity": TradeOpportunityItem,
  "research": ResearchSelectionItem,
  // Every informational group renders the same way: the category decides where a line sits, not how it looks.
  "military-news": InformationalItem,
  "diplomacy-news": InformationalItem,
  "domestic-news": InformationalItem,
};

export interface NotificationGroupProps {
  group: NotificationGroup;
  expanded: boolean;
  onToggle: () => void;
  onClickItem: (item: NotificationItem) => void;
}

export default function NotificationGroup({ group, expanded, onToggle, onClickItem }: NotificationGroupProps) {
  const count = group.items.length;

  const headerText = useMemo(() => `${group.label} (${count})`, [group.label, count]);

  const ItemComponent = itemComponentMap[group.type];

  return (
    <div className="border border-slate-200 rounded-md overflow-hidden bg-white">
      <button
        type="button"
        className="w-full flex items-center gap-2 px-2 py-1 bg-stone-50 hover:bg-stone-100 text-left"
        onClick={onToggle}
        aria-expanded={expanded}>
        <div className="w-6 h-6 flex items-center justify-center flex-none">
          {group.iconSrc && <img src={group.iconSrc} alt={group.iconAlt ?? ""} className="block w-6 h-6 object-contain" draggable={false} />}
        </div>
        <span className="flex-1 text-sm font-semibold text-slate-900">{headerText}</span>
        <span className="text-slate-600 flex-none">{expanded ? <FaChevronDown className="text-xs" /> : <FaChevronRight className="text-xs" />}</span>
      </button>

      {expanded && (
        <div className="px-2 py-1">
          <div className="flex flex-col gap-0.5">
            {group.items.map((item) => (
              <ItemComponent key={item.id} item={item} onClickItem={onClickItem} />
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
