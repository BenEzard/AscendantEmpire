import { useState } from "react";
import { fireEvent, render, screen } from "@testing-library/react";
import TabGroup from "../TabGroup";

function Harness() {
  const [activeTab, setActiveTab] = useState("first");

  return (
    <TabGroup
      label="Example"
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

  it("moves selection and focus with the arrow keys, wrapping at the ends", () => {
    render(<Harness />);

    fireEvent.keyDown(screen.getByRole("tab", { name: "First" }), { key: "ArrowLeft" });
    expect(screen.getByRole("tab", { name: "Second", selected: true })).toHaveFocus();

    fireEvent.keyDown(screen.getByRole("tab", { name: "Second" }), { key: "ArrowRight" });
    expect(screen.getByRole("tab", { name: "First", selected: true })).toHaveFocus();
  });
});
