import { fireEvent, render, screen } from "@testing-library/react";

import SidePanel, { type SidePanelTab } from "@/features/sidepanel/SidePanel";
import { saveSidePanelPinned } from "@/features/sidepanel/storage/sidePanelPinStorage";
import type { NotificationGroup } from "../types";
import { useNotificationsTab } from "../useNotificationsTab";

const NEWS: NotificationGroup = { type: "domestic-news", label: "Domestic", items: [{ id: "news-1", label: "First news", isHandled: false }] };
const TREATIES: NotificationGroup = {
  type: "diplomacy-news",
  label: "Diplomacy",
  items: [
    { id: "treaty-1", label: "First treaty", isHandled: false },
    { id: "treaty-2", label: "Second treaty", isHandled: false },
  ],
};
const OTHER_TAB: SidePanelTab = { key: "other", label: "Other", icon: null, isAvailable: true, content: "Other content" };

const ignoreClick = () => {};

function Harness({ groups }: { groups: NotificationGroup[] }) {
  return <SidePanel toolbarBottomPx={0} tabs={[useNotificationsTab(groups, ignoreClick), OTHER_TAB]} />;
}

const clickTab = (name: string) => fireEvent.click(screen.getByRole("tab", { name }));

describe("useNotificationsTab", () => {
  beforeEach(() => {
    localStorage.clear();
    saveSidePanelPinned(true);
  });

  it.each([{ groups: [] }, { groups: [NEWS] }, { groups: [NEWS, TREATIES] }])("is offered with its item count only while there are items: $groups.length", ({ groups }) => {
    render(<Harness groups={groups} />);
    const count = groups.flatMap((group) => group.items).length;

    expect(screen.queryByRole("tab", { name: "Notifications" }) != null).toBe(count > 0);
    expect(screen.queryByRole("button", { name: `Notifications (${count})` }) != null).toBe(count > 0);
  });

  it("expands a group that arrives later, and keeps a collapsed one collapsed through a refresh and a change of tab", () => {
    const { rerender } = render(<Harness groups={[NEWS]} />);
    fireEvent.click(screen.getByRole("button", { name: /^Domestic/ }));

    rerender(<Harness groups={[NEWS, TREATIES]} />);
    clickTab("Other");
    clickTab("Notifications");

    expect(screen.getByRole("button", { name: /^Domestic/ })).toHaveAttribute("aria-expanded", "false");
    expect(screen.getByRole("button", { name: /^Diplomacy/ })).toHaveAttribute("aria-expanded", "true");
  });
});
