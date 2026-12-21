import { render, screen, within } from "@testing-library/react";

import TerritoryExpansionTable from "../TerritoryExpansionTable";

describe("TerritoryExpansionTable", () => {
  /** The status is what separates the ground being worked from the ground still to be expanded to. */
  it("shows each tile's status", () => {
    render(
      <TerritoryExpansionTable
        order={[
          { tileKey: "10,10", x: 10, y: 10, number: 1, isOccupied: false, status: "Harvested" },
          { tileKey: "11,10", x: 11, y: 10, number: 2, isOccupied: false, status: "PartiallyHarvested" },
          { tileKey: "12,10", x: 12, y: 10, number: 3, isOccupied: false, status: "Planned" },
        ]}
      />,
    );

    const rows = within(screen.getByRole("table", { name: "Expansion order" })).getAllByRole("row");

    expect(rows.map((row) => row.textContent)).toEqual(["CoordOrderStatus", "10, 101Harvested", "11, 102Partially Harvested", "12, 103Planned"]);
  });
});
