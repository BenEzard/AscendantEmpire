import { fireEvent, render, screen } from "@testing-library/react";

import type { PlayerNotification } from "../api/notificationsApi";
import NotificationsHost from "../NotificationsHost";
import { loadNotificationPanelPinned, saveNotificationPanelPinned } from "../storage/notificationPanelPinStorage";
import { NotificationsProvider } from "../useNotifications";

// A pinned panel opens by itself whenever there is something to show; an unpinned one waits to be asked.

const NO_END_TURN_ACTIONS: never[] = [];
const NO_SIGHTING_REPORTS: never[] = [];
const SIGHTING_CONTEXT = {};

const NONE: PlayerNotification[] = [];
const POTTERY = [notification("Technology", "Technology discovered: Pottery")];
const POTTERY_AND_TREATY = [...POTTERY, notification("Diplomacy", "A treaty was signed")];

function notification(category: PlayerNotification["category"], message: string): PlayerNotification {
  return { notificationType: "TechnologyDiscovered", category, message, xCoord: null, yCoord: null, subjectPlayerId: null };
}

function renderHost(initial: PlayerNotification[]) {
  const onPanelOpenChange = vi.fn();
  const ui = (playerNotifications: PlayerNotification[]) => (
    <NotificationsProvider
      endTurnActions={NO_END_TURN_ACTIONS}
      sightingReports={NO_SIGHTING_REPORTS}
      sightingDescriptionContext={SIGHTING_CONTEXT}
      playerNotifications={playerNotifications}>
      <NotificationsHost
        toolbarBottomPx={0}
        onPanTo={() => {}}
        onOpenDialog={() => {}}
        onSelectForce={() => {}}
        onOpenIntroduction={() => {}}
        onOpenBattleMap={() => {}}
        onPanelOpenChange={onPanelOpenChange}
      />
    </NotificationsProvider>
  );
  const { rerender } = render(ui(initial));

  return { onPanelOpenChange, setNotifications: (next: PlayerNotification[]) => rerender(ui(next)) };
}

// The closed panel stays mounted but aria-hidden, which is what keeps its buttons out of role queries.
const queryPin = () => screen.queryByRole("button", { name: "Keep notifications open" });
const clickEnvelope = () => fireEvent.click(screen.getByRole("button", { name: /^Notifications \(/ }));
const clickClose = () => fireEvent.click(screen.getByRole("button", { name: "Close" }));

describe("NotificationsHost", () => {
  beforeEach(() => localStorage.clear());

  it("starts closed when the panel is not pinned", () => {
    renderHost(POTTERY);

    expect(queryPin()).toBeNull();
  });

  it("starts open with its groups expanded when the panel is pinned", () => {
    saveNotificationPanelPinned(true);
    renderHost(POTTERY);

    expect(queryPin()).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByText("Technology discovered: Pottery")).toBeInTheDocument();
  });

  it("remembers the pin being switched on and off, leaving the panel open either way", () => {
    renderHost(POTTERY);
    clickEnvelope();
    expect(queryPin()).toHaveAttribute("aria-pressed", "false");

    fireEvent.click(queryPin()!);
    expect(queryPin()).toHaveAttribute("aria-pressed", "true");
    expect(loadNotificationPanelPinned()).toBe(true);

    fireEvent.click(queryPin()!);
    expect(queryPin()).toHaveAttribute("aria-pressed", "false");
    expect(loadNotificationPanelPinned()).toBe(false);
  });

  it("closes a pinned panel without unpinning it, and opens it again once new notifications follow an empty panel", () => {
    saveNotificationPanelPinned(true);
    const { setNotifications } = renderHost(POTTERY);

    clickClose();
    expect(queryPin()).toBeNull();
    expect(loadNotificationPanelPinned()).toBe(true);

    setNotifications(POTTERY_AND_TREATY);
    expect(queryPin()).toBeNull();

    setNotifications(NONE);
    setNotifications(POTTERY);
    expect(queryPin()).not.toBeNull();
  });

  it("stays closed after emptying when the panel is not pinned", () => {
    const { setNotifications } = renderHost(POTTERY);
    clickEnvelope();

    setNotifications(NONE);
    setNotifications(POTTERY);

    expect(queryPin()).toBeNull();
  });

  it("claims no screen space for a pinned panel with nothing in it", () => {
    saveNotificationPanelPinned(true);
    const { onPanelOpenChange, setNotifications } = renderHost(NONE);

    expect(queryPin()).toBeNull();
    expect(onPanelOpenChange).toHaveBeenLastCalledWith(false);

    setNotifications(POTTERY);
    expect(onPanelOpenChange).toHaveBeenLastCalledWith(true);
  });

  it("expands a group that arrives after the pinned panel has opened", () => {
    saveNotificationPanelPinned(true);
    const { setNotifications } = renderHost(POTTERY);

    setNotifications(POTTERY_AND_TREATY);

    expect(screen.getByText("A treaty was signed")).toBeInTheDocument();
  });

  it("keeps a collapsed group collapsed when the feed refreshes", () => {
    saveNotificationPanelPinned(true);
    const { setNotifications } = renderHost(POTTERY);

    fireEvent.click(screen.getByRole("button", { name: /^Research/ }));
    setNotifications(POTTERY_AND_TREATY);

    expect(screen.queryByText("Technology discovered: Pottery")).toBeNull();
  });
});

describe("notificationPanelPinStorage", () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => vi.restoreAllMocks());

  it("reads an unrecognised stored value as not pinned", () => {
    saveNotificationPanelPinned(true);
    localStorage.setItem(localStorage.key(0)!, "{nonsense");

    expect(loadNotificationPanelPinned()).toBe(false);
  });

  it("falls back to not pinned when the browser refuses storage", () => {
    vi.spyOn(Storage.prototype, "getItem").mockImplementation(() => {
      throw new Error("denied");
    });
    vi.spyOn(Storage.prototype, "setItem").mockImplementation(() => {
      throw new Error("denied");
    });

    expect(loadNotificationPanelPinned()).toBe(false);
    expect(() => saveNotificationPanelPinned(true)).not.toThrow();
  });
});
