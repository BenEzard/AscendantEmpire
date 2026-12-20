import type { InformationCategory, PlayerNotification } from "./api/notificationsApi";
import type { NotificationGroup, NotificationGroupType, NotificationItem } from "./types";
import { notificationGroupTypeMeta } from "./types";

/**
 * Which group each informational category lands in.
 *
 * Partial, so a category this client has never heard of resolves to nothing and its notifications are dropped rather than crashing the panel — the server can
 * gain a category before the client does.
 */
const GROUP_TYPE_BY_CATEGORY: Partial<Record<InformationCategory, NotificationGroupType>> = {
  Military: "military-news",
  Technology: "research",
  Diplomacy: "diplomacy-news",
  DomesticManagement: "domestic-news",
};

/**
 * Turns the player's digest into the panel's informational groups.
 *
 * The server has already composed each sentence and decided the order, so nothing is re-sorted here. An item about a people opens their introduction. The rest
 * carry no action: a notification reports what changed rather than asking for anything, and one that could take the player somewhere arrives with coordinates.
 *
 * @param portraitPathByPlayerId The rulers the player has met. An item about anybody missing from it has no picture.
 */
export function buildInformationalNotificationGroups(
  notifications: readonly PlayerNotification[],
  portraitPathByPlayerId?: ReadonlyMap<number, string>,
): NotificationGroup[] {
  const itemsByGroupType = new Map<NotificationGroupType, NotificationItem[]>();

  notifications.forEach((notification, index) => {
    const groupType = GROUP_TYPE_BY_CATEGORY[notification.category];

    if (groupType == null) {
      return;
    }

    const item: NotificationItem = {
      // Prefixed so it can never collide with an end-turn or sighting id, and indexed because a digest has no row ids of its own — the server composes several
      // rows into one line, so there is nothing stable underneath it to key on.
      id: `info:${index}`,
      label: notification.message,
      // `||` rather than `??`: a ruler with no portrait has an empty path.
      iconSrc: (notification.subjectPlayerId != null && portraitPathByPlayerId?.get(notification.subjectPlayerId)) || undefined,
      location: notification.xCoord != null && notification.yCoord != null ? { x: notification.xCoord, y: notification.yCoord } : undefined,
      action: notification.subjectPlayerId != null ? { kind: "open-introduction", playerId: notification.subjectPlayerId } : { kind: "none" },
      isHandled: false,
    };

    const existing = itemsByGroupType.get(groupType);
    if (existing) {
      existing.push(item);
    } else {
      itemsByGroupType.set(groupType, [item]);
    }
  });

  return [...itemsByGroupType].map(([type, items]) => ({
    type,
    label: notificationGroupTypeMeta[type].label,
    items,
  }));
}
