import { useCallback } from "react";
import SidePanel from "@/features/sidepanel/SidePanel";
import type { NotificationItem } from "./types";
import { useNotifications } from "./useNotifications";
import { useNotificationsTab } from "./useNotificationsTab";

export interface NotificationsHostProps {
  toolbarBottomPx: number;
  onPanTo: (x: number, y: number) => void;
  onOpenDialog: (dialog: "unit-orders" | "trade" | "city" | "research", payload?: unknown) => void;
  onSelectForce: (x: number, y: number, forceId: number, recordTypeId: number) => void;
  onOpenIntroduction: (playerId: number) => void;
  onOpenBattleMap: (x: number, y: number) => void;
  onPanelOpenChange?: (open: boolean) => void;
}

/** The campaign map's side panel, holding its notifications. A battle map shows its own. */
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

  const notificationsTab = useNotificationsTab(groups, onClickItem);

  return <SidePanel toolbarBottomPx={toolbarBottomPx} tabs={[notificationsTab]} onOpenChange={onPanelOpenChange} />;
}
