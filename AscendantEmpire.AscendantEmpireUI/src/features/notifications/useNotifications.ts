import { createContext, createElement, useCallback, useContext, useMemo, useState, type ReactNode } from "react";
import type { PossibleAction } from "@/features/game/api/turnApi";
import type { SightingReport } from "@/features/intelligence/api/intelligenceApi";
import type { SightingDescriptionContext } from "@/features/intelligence/describeSightingReport";
import type { PlayerNotification } from "./api/notificationsApi";
import type { NotificationGroup, NotificationGroupType, NotificationItem } from "./types";
import { notificationGroupTypeMeta } from "./types";
import { buildEndTurnActionGroups } from "./endTurnActionNotifications";
import { buildSightingReportGroups } from "./sightingReportNotifications";
import { buildInformationalNotificationGroups } from "./informationalNotifications";

export interface UseNotificationsResult {
  groups: NotificationGroup[];
  totalCount: number;
  /** Dismiss one item outright. */
  removeItem: (id: string) => void;
  /** Mark one item dealt with. Handled and removed amount to the same thing here: the item leaves the panel. */
  markHandled: (id: string) => void;
  clearAll: () => void;
}

const NotificationsContext = createContext<UseNotificationsResult | null>(null);

/** The id prefix end-turn items carry, so their dismissals can be reset without touching anything else's. See `buildEndTurnActionGroups`. */
const END_TURN_ITEM_ID_PREFIX = "end-turn:";

export interface NotificationsProviderProps {
  /**
   * The actions the server last reported as outstanding when the player asked to end their turn.
   *
   * The provider derives its groups from this rather than owning them, so the caller that made the request stays the single source of truth for what
   * the server said — and clearing it (an ended turn, a closed game) empties the panel with it.
   */
  endTurnActions: PossibleAction[];
  /** The player's intelligence feed, as the API last reported it. Derived from in the same way as the end-turn actions. */
  sightingReports: SightingReport[];
  /** Names for the ids a report carries. Should be memoised by the caller, since a fresh object re-derives every group. */
  sightingDescriptionContext: SightingDescriptionContext;
  /** The player's digest of what changed in the round that just closed, as the API last reported it. Derived from in the same way as the other two. */
  playerNotifications: PlayerNotification[];
  /** Map images by template, for drawing each Force that still needs orders. */
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  /** Ruler portraits by player, for drawing a line about a people the player has met. */
  portraitPathByPlayerId?: ReadonlyMap<number, string>;
  children: ReactNode;
}

/** High-priority items first, every other item keeping its place: the sort is stable. */
function highPriorityFirst(items: NotificationItem[]): NotificationItem[] {
  return [...items].sort((a, b) => Number(b.isHighPriority ?? false) - Number(a.isHighPriority ?? false));
}

/**
 * One group per type, items concatenated in source order.
 *
 * More than one source can feed a type — the Research group takes both the outstanding project choice and the technology news — so groups are merged
 * rather than one replacing another.
 */
function mergeGroupsByType(groups: NotificationGroup[]): NotificationGroup[] {
  const byType = new Map<NotificationGroupType, NotificationGroup>();

  for (const group of groups) {
    const existing = byType.get(group.type);
    if (existing) {
      byType.set(group.type, { ...existing, items: [...existing.items, ...group.items] });
    } else {
      byType.set(group.type, group);
    }
  }

  return [...byType.values()];
}

function useNotificationsState(
  endTurnActions: PossibleAction[],
  sightingReports: SightingReport[],
  sightingDescriptionContext: SightingDescriptionContext,
  playerNotifications: PlayerNotification[],
  unitImageSrcByUnitTemplateId: ReadonlyMap<number, string> | undefined,
  portraitPathByPlayerId: ReadonlyMap<number, string> | undefined,
): UseNotificationsResult {
  // Items the player has dealt with or waved away. Held apart from the groups because the groups are derived, so there is nowhere in them to record it.
  const [dismissedIds, setDismissedIds] = useState<ReadonlySet<string>>(() => new Set());

  // A fresh check makes previous end-turn dismissals meaningless: they were judgements about the last list, and anything still outstanding has just been
  // reported again. Without this an item waved away once would stay invisible for the rest of the game.
  //
  // Only the end-turn dismissals, though. A sighting the player has read and dismissed is a statement about that report, which has not changed just because
  // they pressed End Turn again, and it would be irritating to have it come back. Adjusted during render, so a stale dismissal never hides a fresh item.
  const [seenEndTurnActions, setSeenEndTurnActions] = useState(endTurnActions);
  if (endTurnActions !== seenEndTurnActions) {
    setSeenEndTurnActions(endTurnActions);
    setDismissedIds((prev) => new Set([...prev].filter((id) => !id.startsWith(END_TURN_ITEM_ID_PREFIX))));
  }

  const removeItem = useCallback((id: string) => {
    setDismissedIds((prev) => new Set(prev).add(id));
  }, []);

  // Handling an item and removing it come to the same thing while every notification is an outstanding action or a report: either way it stops asking.
  const markHandled = removeItem;

  const normalizedGroups = useMemo(() => {
    const filtered = mergeGroupsByType([
      ...buildEndTurnActionGroups(endTurnActions, unitImageSrcByUnitTemplateId),
      ...buildSightingReportGroups(sightingReports, sightingDescriptionContext),
      ...buildInformationalNotificationGroups(playerNotifications, portraitPathByPlayerId),
    ])
      .map((group) => ({ ...group, items: highPriorityFirst(group.items.filter((item) => !item.isHandled && !dismissedIds.has(item.id))) }))
      .filter((group) => group.items.length > 0);

    filtered.sort((a, b) => {
      const aMeta = notificationGroupTypeMeta[a.type];
      const bMeta = notificationGroupTypeMeta[b.type];
      const orderDiff = (aMeta?.displayOrder ?? 0) - (bMeta?.displayOrder ?? 0);
      if (orderDiff !== 0) return orderDiff;
      return a.label.localeCompare(b.label);
    });

    return filtered;
  }, [endTurnActions, unitImageSrcByUnitTemplateId, sightingReports, sightingDescriptionContext, playerNotifications, portraitPathByPlayerId, dismissedIds]);

  const clearAll = useCallback(() => {
    setDismissedIds(new Set(normalizedGroups.flatMap((group) => group.items.map((item) => item.id))));
  }, [normalizedGroups]);

  const totalCount = useMemo(() => normalizedGroups.reduce((sum, group) => sum + group.items.length, 0), [normalizedGroups]);

  return {
    groups: normalizedGroups,
    totalCount,
    removeItem,
    markHandled,
    clearAll,
  };
}

export function NotificationsProvider({
  endTurnActions,
  sightingReports,
  sightingDescriptionContext,
  playerNotifications,
  unitImageSrcByUnitTemplateId,
  portraitPathByPlayerId,
  children,
}: NotificationsProviderProps) {
  const value = useNotificationsState(
    endTurnActions,
    sightingReports,
    sightingDescriptionContext,
    playerNotifications,
    unitImageSrcByUnitTemplateId,
    portraitPathByPlayerId,
  );
  return createElement(NotificationsContext.Provider, { value }, children);
}

export function useNotifications(): UseNotificationsResult {
  const ctx = useContext(NotificationsContext);
  if (!ctx) throw new Error("useNotifications must be used within <NotificationsProvider>");
  return ctx;
}
