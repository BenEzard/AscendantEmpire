import { renderHook } from "@testing-library/react";
import type { ReactNode } from "react";

import type { PossibleAction } from "@/features/game/api/turnApi";
import type { PlayerNotification } from "../api/notificationsApi";
import { NotificationsProvider, useNotifications } from "../useNotifications";

// The provider derives its groups from three sources it does not own. What matters here is that the informational one joins the other two, and counts.

const NO_END_TURN_ACTIONS: never[] = [];
const NO_SIGHTING_REPORTS: never[] = [];

function wrapperFor(playerNotifications: PlayerNotification[], endTurnActions: PossibleAction[] = NO_END_TURN_ACTIONS) {
  return function Wrapper({ children }: { children: ReactNode }) {
    return (
      <NotificationsProvider
        endTurnActions={endTurnActions}
        sightingReports={NO_SIGHTING_REPORTS}
        sightingDescriptionContext={{}}
        playerNotifications={playerNotifications}>
        {children}
      </NotificationsProvider>
    );
  };
}

function notification(message: string): PlayerNotification {
  return { notificationType: "TechnologyDiscovered", category: "Technology", message, xCoord: null, yCoord: null, subjectPlayerId: null };
}

function forceAction(id: number, isHighPriority: boolean): PossibleAction {
  return {
    category: "Military",
    type: "ForceNeedsOrders",
    description: `Force ${id}`,
    isHighPriority,
    xCoord: 1,
    yCoord: 1,
    id,
    recordTypeId: 1,
    unitTemplateId: null,
    healthyCount: null,
    injuredCount: null,
    initialStrength: null,
  };
}

const RESEARCH_SELECTION_ACTION: PossibleAction = {
  ...forceAction(0, true),
  category: "Technology",
  type: "ResearchSelection",
  description: "No research project is selected.",
  xCoord: null,
  yCoord: null,
  recordTypeId: 0,
};

const MIXED_PRIORITY_ACTIONS =[forceAction(1, false), forceAction(2, true), forceAction(3, false), forceAction(4, true)];

describe("useNotifications", () => {
  it("includes the research group when given technology notifications", () => {
    const { result } = renderHook(() => useNotifications(), { wrapper: wrapperFor([notification("Technology discovered: Pottery")]) });

    expect(result.current.groups.map((group) => group.type)).toEqual(["research"]);
    expect(result.current.groups[0].items[0].label).toBe("Technology discovered: Pottery");
  });

  it("merges the project choice and technology news into one research group, the choice first", () => {
    const { result } = renderHook(() => useNotifications(), {
      wrapper: wrapperFor([notification("Technology discovered: Pottery")], [RESEARCH_SELECTION_ACTION]),
    });

    expect(result.current.groups.map((group) => group.type)).toEqual(["research"]);
    expect(result.current.groups[0].items.map((item) => item.label)).toEqual(["No research project is selected.", "Technology discovered: Pottery"]);
  });

  it("counts informational items in totalCount, so the panel is reachable when the only news is informational", () => {
    const { result } = renderHook(() => useNotifications(), { wrapper: wrapperFor([notification("Technology discovered: Pottery")]) });

    expect(result.current.totalCount).toBe(1);
  });

  it("has nothing to show when every source is empty", () => {
    const { result } = renderHook(() => useNotifications(), { wrapper: wrapperFor([]) });

    expect(result.current.groups).toEqual([]);
    expect(result.current.totalCount).toBe(0);
  });

  it("lists high-priority items first in their group, each side keeping its order", () => {
    const { result } = renderHook(() => useNotifications(), { wrapper: wrapperFor([], MIXED_PRIORITY_ACTIONS) });

    expect(result.current.groups[0].items.map((item) => item.label)).toEqual(["Force 2", "Force 4", "Force 1", "Force 3"]);
  });
});
