import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import CollapsibleSection from "../CollapsibleSection";

describe("CollapsibleSection", () => {
  it("starts open, showing its content under its title", () => {
    render(<CollapsibleSection title="Resources">Table here</CollapsibleSection>);

    expect(screen.getByRole("button", { name: "Resources" })).toHaveAttribute("aria-expanded", "true");
    expect(screen.getByText("Table here")).toBeInTheDocument();
  });

  it("folds its content away when its title is clicked, and back again", async () => {
    render(<CollapsibleSection title="Resources">Table here</CollapsibleSection>);

    await userEvent.click(screen.getByRole("button", { name: "Resources" }));

    expect(screen.getByRole("button", { name: "Resources" })).toHaveAttribute("aria-expanded", "false");
    expect(screen.queryByText("Table here")).not.toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Resources" }));

    expect(screen.getByText("Table here")).toBeInTheDocument();
  });

  it("can start closed", () => {
    render(
      <CollapsibleSection title="Resources" defaultOpen={false}>
        Table here
      </CollapsibleSection>,
    );

    expect(screen.queryByText("Table here")).not.toBeInTheDocument();
  });

  it("when controlled, follows isOpen and reports clicks instead of toggling itself", async () => {
    const onToggle = vi.fn();
    render(
      <CollapsibleSection title="Resources" isOpen={false} onToggle={onToggle}>
        Table here
      </CollapsibleSection>,
    );

    await userEvent.click(screen.getByRole("button", { name: "Resources" }));

    expect(onToggle).toHaveBeenCalledTimes(1);
    expect(screen.queryByText("Table here")).not.toBeInTheDocument();
  });
});
