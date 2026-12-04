import { renderHook } from "@testing-library/react";
import type { ReactNode } from "react";

import type { PlayerNotification } from "../api/notificationsApi";
import { NotificationsProvider, useNotifications } from "../useNotifications";

// The provider derives its groups from three sources it does not own. What matters here is that the informational one joins the other two, and counts.

const NO_END_TURN_ACTIONS: never[] = [];
const NO_SIGHTING_REPORTS: never[] = [];

function wrapperFor(playerNotifications: PlayerNotification[]) {
  return function Wrapper({ children }: { children: ReactNode }) {
    return (
      <NotificationsProvider
        endTurnActions={NO_END_TURN_ACTIONS}
        sightingReports={NO_SIGHTING_REPORTS}
        sightingDescriptionContext={{}}
        playerNotifications={playerNotifications}>
        {children}
      </NotificationsProvider>
    );
  };
}

function notification(message: string): PlayerNotification {
  return { notificationType: "TechnologyDiscovered", category: "Technology", message, xCoord: null, yCoord: null };
}

describe("useNotifications", () => {
  it("includes the technology group when given player notifications", () => {
    const { result } = renderHook(() => useNotifications(), { wrapper: wrapperFor([notification("Technology discovered: Pottery")]) });

    expect(result.current.groups.map((group) => group.type)).toEqual(["technology-news"]);
    expect(result.current.groups[0].items[0].label).toBe("Technology discovered: Pottery");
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
});
