// Behaviour tests for SearchTable's column filter: how it combines with the search text, and what happens when its chosen value disappears.

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import SearchTable from "../SearchTable";

interface Row {
  name: string;
  type: string;
}

const rows: Row[] = [
  { name: "Stealth", type: "Combat" },
  { name: "Stealthy Swimmer", type: "Movement" },
  { name: "Armoured", type: "Combat" },
];

const table = (items: Row[]) => (
  <SearchTable<Row>
    items={items}
    getKey={(row) => row.name}
    getSearchText={(row) => row.name}
    onActivate={() => {}}
    columns={[
      { header: "Name", renderCell: (row) => row.name },
      { header: "Type", renderCell: (row) => row.type, getFilterValue: (row) => row.type },
    ]}
  />
);

const typeFilter = () => screen.getByRole("combobox", { name: "Filter by Type" });
const shownNames = () => screen.getAllByRole("row").slice(1).map((row) => row.querySelector("td")?.textContent);

describe("column filter", () => {
  it("offers a dropdown only for columns that opt in, listing each value once", () => {
    render(table(rows));

    expect(screen.getAllByRole("combobox")).toHaveLength(1);
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["Type: All", "Combat", "Movement"]);
  });

  it("shows only rows matching both the chosen value and the search text", async () => {
    const user = userEvent.setup();
    render(table(rows));

    await user.selectOptions(typeFilter(), "Combat");
    expect(shownNames()).toEqual(["Stealth", "Armoured"]);

    await user.type(screen.getByRole("textbox"), "stealth");
    expect(shownNames()).toEqual(["Stealth"]);
  });

  it("falls back to all rows when a refresh removes the chosen value", async () => {
    const user = userEvent.setup();
    const { rerender } = render(table(rows));
    await user.selectOptions(typeFilter(), "Movement");

    rerender(table(rows.filter((row) => row.type !== "Movement")));

    expect(typeFilter()).toHaveValue("");
    expect(shownNames()).toEqual(["Stealth", "Armoured"]);
  });
});
