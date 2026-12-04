// The shared ToolBar's trailing region: that it renders what it is given, renders nothing when it is not, and
// changes neither the presence nor the order of the button groups either way.
//
// That last part is the whole point of pinning the region with `margin-left: auto` rather than reordering the
// container, so it is what these tests hold still.
//
// Then the accessible names, which the toolbar's buttons once had only inside a hover bubble nothing pointed at.

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import ToolBar, { type ToolBarGroup } from "../toolbar/Toolbar";

const groups: ToolBarGroup[] = [
  { caption: "Game", buttons: [{ key: "new", tooltip: "New game", icon: <span>N</span> }] },
  { caption: "Structures", buttons: [{ key: "end", tooltip: "End turn", icon: <span>E</span> }] },
];

/** The captions of the button groups, in the order they are laid out. */
function groupCaptions(): string[] {
  return Array.from(document.querySelectorAll(".toolbar-caption")).map((caption) => caption.textContent ?? "");
}

describe("the trailing region", () => {
  it("renders the content it is given", () => {
    render(<ToolBar groups={groups} trailing={<span>Empress Aelara</span>} />);

    expect(screen.getByText("Empress Aelara")).toBeInTheDocument();
    expect(document.querySelector(".toolbar-trailing")).not.toBeNull();
  });

  it("renders no region at all when none is given, so existing callers are unchanged", () => {
    render(<ToolBar groups={groups} />);

    expect(document.querySelector(".toolbar-trailing")).toBeNull();
  });

  it("leaves the button groups and their order exactly as they are", () => {
    const { unmount } = render(<ToolBar groups={groups} />);
    const withoutTrailing = groupCaptions();
    unmount();

    render(<ToolBar groups={groups} trailing={<span>Empress Aelara</span>} />);

    expect(groupCaptions()).toEqual(withoutTrailing);
    expect(groupCaptions()).toEqual(["Game", "Structures"]);
  });
});

describe("accessible names", () => {
  it("names every icon button, with no bubble open and nothing but an icon inside it", () => {
    render(<ToolBar groups={groups} />);

    expect(document.querySelector('[role="tooltip"]')).toBeNull();
    expect(screen.getByRole("button", { name: "New game" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "End turn" })).toBeInTheDocument();
  });

  // The hint is the only word a screen reader gets about the second action, which has no visible affordance at all.
  it("folds the middle-click hint into the name, exactly as the bubble reads it", () => {
    const withMiddleClick: ToolBarGroup[] = [
      {
        caption: "Dev Tools",
        buttons: [{ key: "vision", tooltip: "Check Vision", icon: <span>V</span>, onMiddleClick: () => {}, middleClickHint: "settings" }],
      },
    ];

    render(<ToolBar groups={withMiddleClick} />);

    expect(screen.getByRole("button", { name: "Check Vision (middle-click: settings)" })).toBeInTheDocument();
  });

  it("exposes each button group under its caption, which a role-less div would have dropped", () => {
    render(<ToolBar groups={groups} />);

    expect(screen.getByRole("group", { name: "Game" })).toBeInTheDocument();
    expect(screen.getByRole("group", { name: "Structures" })).toBeInTheDocument();
  });

  // The name must not swallow the toggle state: colour alone can't carry it, and aria-pressed is what does.
  it("leaves aria-pressed carrying the active state", () => {
    const toggles: ToolBarGroup[] = [{ caption: "Dev Tools", buttons: [{ key: "vision", tooltip: "Check Vision", icon: <span>V</span>, active: true }] }];

    render(<ToolBar groups={toggles} />);

    expect(screen.getByRole("button", { name: "Check Vision" })).toHaveAttribute("aria-pressed", "true");
  });

  it("wraps no bubble of its own around a rendered control, which brings its own name and bubble", async () => {
    const rendered: ToolBarGroup[] = [
      { caption: "Map", buttons: [{ key: "map-menu", tooltip: "Map", render: () => <button type="button" aria-label="Map menu" /> }] },
    ];

    render(<ToolBar groups={rendered} />);
    await userEvent.setup().hover(screen.getByRole("button", { name: "Map menu" }));

    expect(document.querySelector('[role="tooltip"]')).toBeNull();
  });
});
