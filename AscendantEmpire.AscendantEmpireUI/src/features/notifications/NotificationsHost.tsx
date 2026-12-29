import { useCallback } from "react";
import type { NotificationItem } from "./types";
import NotificationsDock from "./NotificationsDock";
import { useNotifications } from "./useNotifications";

export interface NotificationsHostProps {
  toolbarBottomPx: number;
  onPanTo: (x: number, y: number) => void;
  onOpenDialog: (dialog: "unit-orders" | "trade" | "city" | "research", payload?: unknown) => void;
  onSelectForce: (x: number, y: number, forceId: number, recordTypeId: number) => void;
  onOpenIntroduction: (playerId: number) => void;
  onOpenBattleMap: (x: number, y: number) => void;
  onPanelOpenChange?: (open: boolean) => void;
}

/** The campaign map's notifications. A battle map shows its own. */
export default function NotificationsHost({
  toolbarBottomPx,
  onPanTo,
  onOpenDialog,
  onSelectForce,
  onOpenIntroduction,
  onOpenBattleMap,
  onPanelOpenChange,
}: NotificationsHostProps) {
  const { groups } = useNotifications();

  const onClickItem = useCallback(
    (item: NotificationItem) => {
      if (item.location) {
        onPanTo(item.location.x, item.location.y);
      }

      switch (item.action?.kind) {
        case "open-dialog":
          onOpenDialog(item.action.dialog, item.action.payload);
          break;

        case "select-force":
          if (item.location) {
            onSelectForce(item.location.x, item.location.y, item.action.forceId, item.action.recordTypeId);
          }
          break;

        case "open-introduction":
          onOpenIntroduction(item.action.playerId);
          break;

        case "open-battle-map":
          onOpenBattleMap(item.action.x, item.action.y);
          break;
      }
    },
    [onOpenBattleMap, onOpenDialog, onOpenIntroduction, onPanTo, onSelectForce],
  );

  return <NotificationsDock toolbarBottomPx={toolbarBottomPx} groups={groups} onClickItem={onClickItem} onPanelOpenChange={onPanelOpenChange} />;
}
