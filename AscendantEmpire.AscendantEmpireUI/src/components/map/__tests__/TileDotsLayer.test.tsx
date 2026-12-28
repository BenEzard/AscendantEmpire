import { render, screen } from "@testing-library/react";

import TileDotsLayer from "../TileDotsLayer";

describe("TileDotsLayer", () => {
  it("draws one dot inside each tile, without taking clicks from the tiles underneath", () => {
    render(<TileDotsLayer tileKeys={new Set(["1,2", "3,0"])} columns={4} rows={4} tileSizePx={100} />);

    const layer = screen.getByTestId("tile-dots");

    expect(layer.querySelector("path")).toHaveAttribute("d", "M150 282h0M350 82h0");
    expect(layer).toHaveStyle({ pointerEvents: "none" });
  });
});
