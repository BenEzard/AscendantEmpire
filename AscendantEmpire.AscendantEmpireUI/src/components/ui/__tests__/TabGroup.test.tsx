import { useState } from "react";
import { fireEvent, render, screen } from "@testing-library/react";
import TabGroup, { type TabGroupOrientation } from "../TabGroup";

function Harness({ orientation }: { orientation?: TabGroupOrientation }) {
  const [activeTab, setActiveTab] = useState("first");

  return (
    <TabGroup
      label="Example"
      orientation={orientation}
      activeTab={activeTab}
      onTabChange={setActiveTab}
      tabs={[
        { key: "first", label: "First", content: "First content" },
        { key: "second", label: "Second", content: "Second content" },
      ]}
    />
  );
}

describe("TabGroup", () => {
  it("shows only the chosen tab's content", () => {
    render(<Harness />);
    expect(screen.getByRole("tabpanel", { name: "First" })).toHaveTextContent("First content");

    fireEvent.click(screen.getByRole("tab", { name: "Second" }));

    expect(screen.getByRole("tabpanel", { name: "Second" })).toHaveTextContent("Second content");
    expect(screen.queryByText("First content")).not.toBeInTheDocument();
  });

  it.each([
    { orientation: "horizontal", previous: "ArrowLeft", next: "ArrowRight", ignored: ["ArrowUp", "ArrowDown"] },
    { orientation: "vertical", previous: "ArrowUp", next: "ArrowDown", ignored: ["ArrowLeft", "ArrowRight"] },
  ] as const)("moves selection and focus with the arrow keys along a $orientation row, wrapping at the ends", ({ orientation, previous, next, ignored }) => {
    render(<Harness orientation={orientation} />);
    expect(screen.getByRole("tablist")).toHaveAttribute("aria-orientation", orientation);

    ignored.forEach((key) => fireEvent.keyDown(screen.getByRole("tab", { name: "First" }), { key }));
    expect(screen.getByRole("tab", { name: "First", selected: true })).toBeInTheDocument();

    fireEvent.keyDown(screen.getByRole("tab", { name: "First" }), { key: previous });
    expect(screen.getByRole("tab", { name: "Second", selected: true })).toHaveFocus();

    fireEvent.keyDown(screen.getByRole("tab", { name: "Second" }), { key: next });
    expect(screen.getByRole("tab", { name: "First", selected: true })).toHaveFocus();
  });
});
