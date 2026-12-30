import { render, screen, within } from "@testing-library/react";

import TerritoryExpansionTable from "../TerritoryExpansionTable";

describe("TerritoryExpansionTable", () => {
  /** The status separates the ground being worked from the ground still to be expanded to, and Auto the game's tiles from the player's. */
  it("shows each worked tile's number or Auto with its status, and lists the excluded ones apart", () => {
    render(
      <TerritoryExpansionTable
        order={[
          { tileKey: "10,10", x: 10, y: 10, selection: "Player", number: 1, isOccupied: false, status: "Harvested" },
          { tileKey: "11,10", x: 11, y: 10, selection: "Player", number: 2, isOccupied: false, status: "PartiallyHarvested" },
          { tileKey: "12,10", x: 12, y: 10, selection: "Auto", number: null, isOccupied: false, status: "Planned" },
          { tileKey: "13,10", x: 13, y: 10, selection: "Excluded", number: null, isOccupied: false, status: "Planned" },
        ]}
      />,
    );

    const rows = within(screen.getByRole("table", { name: "Expansion order" })).getAllByRole("row");
    const excluded = within(screen.getByRole("list", { name: "Not used" })).getAllByRole("listitem");

    expect(rows.map((row) => row.textContent)).toEqual(["CoordOrderStatus", "10, 101Harvested", "11, 102Partially Harvested", "12, 10AutoPlanned"]);
    expect(excluded.map((item) => item.textContent)).toEqual(["13, 10"]);
  });
});
