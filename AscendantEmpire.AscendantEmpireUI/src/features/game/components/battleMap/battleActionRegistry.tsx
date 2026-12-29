import type { ReactNode } from "react";
import { FaCircleQuestion } from "react-icons/fa6";
import { GiSplitArrows } from "react-icons/gi";

import type { BattleActionType } from "@/features/game/api/playerBattleMapApi";

/** Partial, because the server may offer an action that this build has not learned yet. */
const BATTLE_ACTION_ICONS: Partial<Record<BattleActionType, ReactNode>> = {
  SplitForce: <GiSplitArrows />,
};

/** The icon for an action on the battle map. Its label is always the server's. */
export function getBattleActionIcon(actionType: BattleActionType): ReactNode {
  return BATTLE_ACTION_ICONS[actionType] ?? <FaCircleQuestion />;
}
