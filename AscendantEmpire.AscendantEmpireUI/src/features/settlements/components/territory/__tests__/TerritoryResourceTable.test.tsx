import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import type { ResourceTable } from "../resourceTableModel";
import TerritoryResourceTable from "../TerritoryResourceTable";

const TABLE: ResourceTable = {
  columns: [
    { key: "yield:forage", name: "Forage", icon: { kind: "standIn" } },
    { key: "yield:wood", name: "Wood", icon: { kind: "image", src: "/wood.png" } },
  ],
  rows: [
    { tileKey: "10,10", x: 10, y: 10, isOccupied: false, cells: new Map([["yield:forage", { value: 3_400, isEstimated: false }]]) },
    { tileKey: "11,10", x: 11, y: 10, isOccupied: false, cells: new Map([["yield:wood", { value: 4, isEstimated: true }]]) },
    { tileKey: "12,10", x: 12, y: 10, isOccupied: true, cells: new Map([["yield:wood", { value: 7, isEstimated: false }]]) },
  ],
  totals: new Map([
    ["yield:forage", { value: 3_400, isEstimated: false }],
    ["yield:wood", { value: 4, isEstimated: true }],
  ]),
};

function rowFor(tileKey: string): HTMLElement {
  return document.querySelector<HTMLElement>(`tr[data-tile-key="${tileKey}"]`)!;
}

describe("TerritoryResourceTable", () => {
  it("shows each tile's quantities in compact form, tilded when estimated", () => {
    render(<TerritoryResourceTable table={TABLE} highlightedTileKey={null} />);

    expect(within(rowFor("10,10")).getByText("3.4k")).toBeInTheDocument();
    expect(within(rowFor("11,10")).getByText("~4")).toBeInTheDocument();
  });

  it("totals the settlement beneath the tiles", () => {
    render(<TerritoryResourceTable table={TABLE} highlightedTileKey={null} />);

    const totalRow = screen.getByTestId("resource-total-row");

    expect(within(totalRow).getByText("3.4k")).toBeInTheDocument();
    expect(within(totalRow).getByText("~4")).toBeInTheDocument();
  });

  /** The header is an icon, so the resource is named by its tooltip, and a resource with no image still gets a header. */
  it("heads each column with its icon, a stand-in where there is none, named by a tooltip", async () => {
    render(<TerritoryResourceTable table={TABLE} highlightedTileKey={null} />);

    expect(screen.getByTestId("resource-icon-stand-in")).toHaveTextContent("Fo");

    await userEvent.hover(screen.getByRole("columnheader", { name: "Wood" }).querySelector("img")!);

    expect(screen.getByRole("tooltip")).toHaveTextContent("Wood");
  });

  /** Only the resources are columns: the tile is identified by the grid hover, not by a label column. */
  it("has a column for each resource and nothing else", () => {
    render(<TerritoryResourceTable table={TABLE} highlightedTileKey={null} />);

    expect(screen.getAllByRole("columnheader")).toHaveLength(TABLE.columns.length);
    expect(rowFor("10,10").querySelectorAll("td, th")).toHaveLength(TABLE.columns.length);
  });

  it("highlights the row of the tile the mouse is over", () => {
    render(<TerritoryResourceTable table={TABLE} highlightedTileKey="11,10" />);

    expect(rowFor("11,10")).toHaveClass("bg-amber-100");
    expect(rowFor("10,10")).not.toHaveClass("bg-amber-100");
  });

  /** An enemy on the tile is the thing to see, so the hover highlight never covers it. */
  it("shades an occupied row red, even while the mouse is over its tile", () => {
    render(<TerritoryResourceTable table={TABLE} highlightedTileKey="12,10" />);

    expect(rowFor("12,10")).toHaveClass("bg-red-300");
    expect(rowFor("12,10")).not.toHaveClass("bg-amber-100");
    expect(rowFor("10,10")).not.toHaveClass("bg-red-300");
  });
});
