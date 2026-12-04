// The exclusive group's accessible names and state. Its radios are icon-only, so a tooltip is all most callers give
// them and that string has to become the name; its dropbutton frames already name themselves and draw their own
// bubble, so the group must not wrap a second one around them.

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import ToolbarExclusiveButtons, { type ToolbarExclusiveItem } from "../toolbar/ToolbarExclusiveButtons";

const items: ToolbarExclusiveItem[] = [
  { type: "button", key: "inspect", icon: <span>I</span>, tooltip: "Inspection" },
  { type: "button", key: "startPosition", icon: <span>S</span>, tooltip: "Start Positions", ariaLabel: "Place a start position" },
  {
    type: "dropbutton",
    key: "river",
    label: "River",
    icon: <span>R</span>,
    tooltip: "Draw rivers along tile edges",
    onClick: () => {},
    items: [{ key: "narrow", label: "Narrow", onSelect: () => {} }],
  },
];

describe("accessible names", () => {
  it("names a radio from its tooltip when the caller gives no label of its own", () => {
    render(<ToolbarExclusiveButtons items={items} value="inspect" onChange={() => {}} />);

    expect(screen.getByRole("radio", { name: "Inspection" })).toBeInTheDocument();
  });

  it("carries the selection in aria-checked and claims no pressed state alongside it", () => {
    render(<ToolbarExclusiveButtons items={items} value="inspect" onChange={() => {}} />);

    const radio = screen.getByRole("radio", { name: "Inspection" });

    expect(radio).toBeChecked();
    expect(radio).not.toHaveAttribute("aria-pressed");
  });

  it("prefers an explicit ariaLabel over the tooltip", () => {
    render(<ToolbarExclusiveButtons items={items} value="inspect" onChange={() => {}} />);

    expect(screen.getByRole("radio", { name: "Place a start position" })).toBeInTheDocument();
    expect(screen.queryByRole("radio", { name: "Start Positions" })).not.toBeInTheDocument();
  });

  // A dropbutton's tooltip can run to a sentence, so its short label is what becomes the name of both its halves.
  it("lets a dropbutton name itself, and shows it one bubble rather than two", async () => {
    render(<ToolbarExclusiveButtons items={items} value="river" onChange={() => {}} />);

    const frame = screen.getByRole("button", { name: "River" });
    expect(screen.getByRole("button", { name: "River menu" })).toBeInTheDocument();

    await userEvent.setup().hover(frame);

    expect(document.querySelectorAll('[role="tooltip"]')).toHaveLength(1);
    expect(screen.getByText("Draw rivers along tile edges")).toBeInTheDocument();
  });
});
