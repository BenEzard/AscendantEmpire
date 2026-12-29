import type { PossibleAction } from "@/features/game/api/turnApi";
import type { NotificationGroup, NotificationGroupType, NotificationItem, NotificationItemAction } from "./types";
import { notificationGroupTypeMeta } from "./types";
import unitIconSrc from "@/assets/units/centurion_40px.png";

// Served from public/ rather than bundled as an import, because the resource catalogue seeds this same path as a Resource's IconPath.
const SANDSTONE_BLOCK_ICON_SRC = "/resources/stone/sandstone-block_40px.png";

// RecordType's numeric values, which the API sends as `recordTypeId`. They are persisted on the server, so they can be relied on not to move.
const RECORD_TYPE_UNIT = 1;
const RECORD_TYPE_COMMAND = 2;
const RECORD_TYPE_STRUCTURE = 3;

/**
 * Works out which notification group an outstanding action belongs in.
 *
 * The notification groups are named for the *reason* something wants attention, while the API describes an action by its broad category and the kind
 * of record it concerns — so the two have to be reconciled here. A city under siege, for instance, is a notification but never an end-turn action,
 * which is why the groups are not simply the API's four categories.
 */
function groupTypeFor(action: PossibleAction): NotificationGroupType {
  // Read off the type rather than the category: a Force in peril is as Military as one needing orders, and may be raised as both.
  if (action.type === "ForceInPeril") {
    return "force-in-peril";
  }

  if (action.type === "ForceHasOrders") {
    return "force-has-orders";
  }

  if (action.type === "BattleNeedsOrders") {
    return "battles";
  }

  switch (action.category) {
    case "Technology":
      return "research";

    case "Diplomacy":
      return "trade-opportunity";

    case "Military":
    case "DomesticManagement":
    default:
      // Structures under military attention are the siege case; anything else military is a Force — a Unit or a Command — that still has orders to give.
      return action.recordTypeId === RECORD_TYPE_STRUCTURE ? "city-under-siege" : "unit-needs-orders";
  }
}

/**
 * What clicking an item does, beyond panning to its tile.
 *
 * Research is the only group with a screen to open: it is an empire-wide decision with no tile to pan to, so without a
 * dialog the item would do nothing at all when clicked. A Force is given its orders where it stands, so its item selects
 * it there. The rest carry no action, and will gain one when their screens exist.
 */
function actionFor(groupType: NotificationGroupType, action: PossibleAction): NotificationItemAction {
  if (groupType === "research") {
    return { kind: "open-dialog", dialog: "research" };
  }

  if (groupType === "unit-needs-orders" || groupType === "force-has-orders" || groupType === "force-in-peril") {
    return { kind: "select-force", forceId: action.id, recordTypeId: action.recordTypeId };
  }

  if (groupType === "battles" && action.xCoord != null && action.yCoord != null) {
    return { kind: "open-battle-map", x: action.xCoord, y: action.yCoord };
  }

  return { kind: "none" };
}

function iconFor(
  groupType: NotificationGroupType,
  action: PossibleAction,
  unitImageSrcByUnitTemplateId: ReadonlyMap<number, string> | undefined,
): Pick<NotificationItem, "iconSrc" | "iconAlt"> {
  switch (groupType) {
    case "unit-needs-orders":
    case "force-has-orders":
    case "force-in-peril": {
      // The generic soldier stands in until the display lookup arrives, or for a Force the server sent no template for.
      const templateImageSrc = action.unitTemplateId == null ? undefined : unitImageSrcByUnitTemplateId?.get(action.unitTemplateId);
      const iconAlt = action.recordTypeId === RECORD_TYPE_COMMAND ? "Command" : "Unit";

      return { iconSrc: templateImageSrc ?? unitIconSrc, iconAlt };
    }

    case "battles":
      return {};

    case "city-under-siege":
      return { iconSrc: SANDSTONE_BLOCK_ICON_SRC, iconAlt: "City" };

    default:
      return { iconSrc: SANDSTONE_BLOCK_ICON_SRC, iconAlt: "Resource" };
  }
}

/**
 * Turns the actions the server reported as outstanding into notification groups.
 *
 * The API returns a flat list; the panel shows one group per kind, in a fixed display order. Groups with nothing in them are dropped rather than
 * rendered empty, so a player with only movement left to do sees one group rather than four.
 */
export function buildEndTurnActionGroups(actions: PossibleAction[], unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>): NotificationGroup[] {
  const byType = new Map<NotificationGroupType, NotificationItem[]>();

  for (const action of actions) {
    const groupType = groupTypeFor(action);
    const { iconSrc, iconAlt } = iconFor(groupType, action, unitImageSrcByUnitTemplateId);

    const item: NotificationItem = {
      // The record id alone is not unique — a Unit and a Structure can share one, and one Force can raise more than one kind of action — so the id
      // carries the group and record type too. It also has to be stable across re-checks, or dismissing an item would not stick.
      id: `end-turn:${groupType}:${action.recordTypeId}:${action.id}`,
      label: action.description,
      detail: action.detail ?? undefined,
      iconSrc,
      iconAlt,
      // A battle opens its own map, so the campaign map is not panned to it.
      location: groupType !== "battles" && action.xCoord != null && action.yCoord != null ? { x: action.xCoord, y: action.yCoord } : undefined,
      action: actionFor(groupType, action),
      isHandled: false,
      isHighPriority: action.isHighPriority,
      health:
        action.healthyCount != null && action.injuredCount != null && action.initialStrength != null
          ? { healthy: action.healthyCount, injured: action.injuredCount, initialStrength: action.initialStrength }
          : undefined,
    };

    const existing = byType.get(groupType);
    if (existing) {
      existing.push(item);
    } else {
      byType.set(groupType, [item]);
    }
  }

  const groups: NotificationGroup[] = [];

  for (const [groupType, items] of byType) {
    groups.push({
      type: groupType,
      label: notificationGroupTypeMeta[groupType].label,
      items,
    });
  }

  return groups;
}

// Re-exported so the record type constants have one home, for whoever next needs to tell a Force from a Structure on the client.
export { RECORD_TYPE_UNIT, RECORD_TYPE_COMMAND, RECORD_TYPE_STRUCTURE };
