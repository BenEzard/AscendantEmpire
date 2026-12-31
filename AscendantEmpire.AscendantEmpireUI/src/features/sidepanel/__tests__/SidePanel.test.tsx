import { fireEvent, render, screen } from "@testing-library/react";

import SidePanel from "../SidePanel";
import { loadSidePanelPinned, saveSidePanelPinned } from "../storage/sidePanelPinStorage";

// Every rule is checked against each combination of tabs with something to show, so none of them depends on what a tab holds.

const ALL_KEYS = ["alpha", "beta"];
const KEY_SETS = [[], ["alpha"], ["beta"], ["alpha", "beta"]];
const PINNED = [true, false];

const STARTS = PINNED.flatMap((pinned) => KEY_SETS.map((available) => ({ pinned, available })));
const CHANGES = PINNED.flatMap((pinned) =>
  KEY_SETS.filter((before) => before.length > 0).flatMap((before) => KEY_SETS.map((after) => ({ pinned, before, after }))),
);

function renderPanel(initial: string[], openingKey?: string) {
  const onOpenChange = vi.fn();
  const ui = (available: string[], openRequest?: { key: string }) => (
    <SidePanel
      toolbarBottomPx={0}
      onOpenChange={onOpenChange}
      openRequest={openRequest}
      tabs={ALL_KEYS.map((key) => ({
        key,
        label: key,
        icon: null,
        isAvailable: available.includes(key),
        opensPanel: key === openingKey,
        content: `${key} content`,
      }))}
    />
  );
  const { rerender } = render(ui(initial));

  return {
    onOpenChange,
    setAvailable: (next: string[]) => rerender(ui(next)),
    requestTab: (key: string) => rerender(ui(initial, { key })),
  };
}

// The closed panel stays mounted but aria-hidden, which is what keeps its buttons out of role queries.
const queryPin = () => screen.queryByRole("button", { name: "Keep side panel open" });
const shownTabs = () => screen.queryAllByRole("tab").map((tab) => tab.textContent);
const activeTab = () => screen.getByRole("tab", { selected: true }).textContent;
const clickTab = (name: string) => fireEvent.click(screen.getByRole("tab", { name }));
const clickClose = () => fireEvent.click(screen.getByRole("button", { name: "Close" }));

describe("SidePanel", () => {
  beforeEach(() => localStorage.clear());

  it.each(STARTS)("starts open only when pinned with something to show: $pinned $available", ({ pinned, available }) => {
    saveSidePanelPinned(pinned);
    const { onOpenChange } = renderPanel(available);
    const isOpen = pinned && available.length > 0;

    expect(shownTabs()).toEqual(isOpen ? available : []);
    expect(onOpenChange).toHaveBeenLastCalledWith(isOpen);
  });

  it.each(PINNED.flatMap((pinned) => ALL_KEYS.flatMap((opening) => KEY_SETS.map((before) => ({ pinned, opening, before })))))(
    "opens at a tab that opens the panel, from the start or when it gains something to show: $pinned $opening $before",
    ({ pinned, opening, before }) => {
      saveSidePanelPinned(pinned);
      const { setAvailable } = renderPanel(before, opening);

      setAvailable(ALL_KEYS);

      expect(activeTab()).toBe(opening);
    },
  );

  it.each(ALL_KEYS)("opens at the tab asked for, each time it is asked: %s", (key) => {
    const { requestTab } = renderPanel(ALL_KEYS);

    requestTab(key);
    expect(activeTab()).toBe(key);

    clickClose();
    expect(shownTabs()).toEqual([]);

    requestTab(key);
    expect(activeTab()).toBe(key);
  });

  it.each(KEY_SETS.map((available) => ({ available })))("offers a button for the first tab with something to show: $available", ({ available }) => {
    renderPanel(available);
    const buttons = screen.queryAllByRole("button");

    expect(buttons.map((button) => button.getAttribute("aria-label"))).toEqual(available.slice(0, 1));

    buttons.forEach((button) => fireEvent.click(button));
    expect(shownTabs()).toEqual(available);
  });

  it.each(CHANGES)("reopens a closed panel only when pinned and a tab gains something to show: $pinned $before to $after", ({ pinned, before, after }) => {
    saveSidePanelPinned(pinned);
    const { setAvailable } = renderPanel(before);
    if (!pinned) {
      fireEvent.click(screen.getByRole("button"));
    }
    clickClose();

    setAvailable(after);

    const arrived = after.filter((key) => !before.includes(key));
    const isOpen = pinned && arrived.length > 0;
    expect(shownTabs()).toEqual(isOpen ? after : []);
    if (isOpen) {
      expect(activeTab()).toBe(arrived[0]);
    }
  });

  it.each(ALL_KEYS)("falls back when the chosen tab empties, and returns to it when it refills: %s", (chosen) => {
    saveSidePanelPinned(true);
    const { setAvailable } = renderPanel(ALL_KEYS);
    const others = ALL_KEYS.filter((key) => key !== chosen);
    clickTab(chosen);

    setAvailable(others);
    expect(activeTab()).toBe(others[0]);

    setAvailable(ALL_KEYS);
    expect(activeTab()).toBe(chosen);
  });

  it.each(ALL_KEYS)("leaves the player on the tab they chose when another gains something to show: %s", (chosen) => {
    saveSidePanelPinned(true);
    const { setAvailable } = renderPanel([chosen]);
    clickTab(chosen);

    setAvailable(ALL_KEYS);

    expect(activeTab()).toBe(chosen);
  });

  it.each(PINNED)("stays closed after emptying while open, unless pinned: %s", (pinned) => {
    saveSidePanelPinned(pinned);
    const { setAvailable } = renderPanel(ALL_KEYS);
    if (!pinned) {
      fireEvent.click(screen.getByRole("button"));
    }

    setAvailable([]);
    setAvailable(ALL_KEYS);

    expect(queryPin() != null).toBe(pinned);
  });

  it.each(PINNED)("remembers the pin being switched, leaving the panel open: %s", (pinned) => {
    saveSidePanelPinned(pinned);
    renderPanel(ALL_KEYS);
    if (!pinned) {
      fireEvent.click(screen.getByRole("button"));
    }

    fireEvent.click(queryPin()!);

    expect(queryPin()).toHaveAttribute("aria-pressed", String(!pinned));
    expect(loadSidePanelPinned()).toBe(!pinned);
  });
});

describe("sidePanelPinStorage", () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => vi.restoreAllMocks());

  it("reads an unrecognised stored value as not pinned", () => {
    saveSidePanelPinned(true);
    localStorage.setItem(localStorage.key(0)!, "{nonsense");

    expect(loadSidePanelPinned()).toBe(false);
  });

  it("falls back to not pinned when the browser refuses storage", () => {
    vi.spyOn(Storage.prototype, "getItem").mockImplementation(() => {
      throw new Error("denied");
    });
    vi.spyOn(Storage.prototype, "setItem").mockImplementation(() => {
      throw new Error("denied");
    });

    expect(loadSidePanelPinned()).toBe(false);
    expect(() => saveSidePanelPinned(true)).not.toThrow();
  });
});
