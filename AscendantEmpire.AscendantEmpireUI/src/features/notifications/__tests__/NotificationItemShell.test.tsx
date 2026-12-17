import { render } from "@testing-library/react";

import NotificationItemShell from "../components/items/NotificationItemShell";
import type { NotificationItem } from "../types";

// An item that does something is a button; one that does nothing is not, so the panel never offers a press that goes nowhere.

function item(overrides: Partial<NotificationItem> = {}): NotificationItem {
  return {
    id: "test:1",
    label: "A thing happened",
    action: { kind: "none" },
    isHandled: false,
    ...overrides,
  };
}

describe("NotificationItemShell", () => {
  it("renders a button for an item with a location, since clicking it pans the map", () => {
    const { container } = render(
      <NotificationItemShell item={item({ location: { x: 4, y: 7 } })} onClickItem={() => {}}>
        A thing happened
      </NotificationItemShell>,
    );

    expect(container.querySelector("button")).not.toBeNull();
  });

  it("renders a button for an item whose action opens a dialog", () => {
    const { container } = render(
      <NotificationItemShell item={item({ action: { kind: "open-dialog", dialog: "research" } })} onClickItem={() => {}}>
        A thing happened
      </NotificationItemShell>,
    );

    expect(container.querySelector("button")).not.toBeNull();
  });

  it("renders a div for an item with neither action nor location", () => {
    const { container } = render(
      <NotificationItemShell item={item()} onClickItem={() => {}}>
        A thing happened
      </NotificationItemShell>,
    );

    expect(container.querySelector("button")).toBeNull();
    expect(container.textContent).toBe("A thing happened");
  });

  it("marks a high-priority item with an exclamation ahead of its content", () => {
    const { getByRole } = render(
      <NotificationItemShell item={item({ isHighPriority: true })} onClickItem={() => {}}>
        A thing happened
      </NotificationItemShell>,
    );

    expect(getByRole("img", { name: "High priority" })).toBeInTheDocument();
  });

  it("draws no exclamation for an ordinary item", () => {
    const { queryByRole } = render(
      <NotificationItemShell item={item()} onClickItem={() => {}}>
        A thing happened
      </NotificationItemShell>,
    );

    expect(queryByRole("img", { name: "High priority" })).toBeNull();
  });
});
