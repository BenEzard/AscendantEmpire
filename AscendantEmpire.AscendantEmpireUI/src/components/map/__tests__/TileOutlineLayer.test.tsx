import { render, screen } from "@testing-library/react";

import TileOutlineLayer from "../TileOutlineLayer";

const outlineOf = (...tileKeys: string[]) => {
  render(<TileOutlineLayer tileKeys={new Set(tileKeys)} columns={4} rows={4} tileSizePx={10} />);

  return screen.getByTestId("tile-outline").querySelector("path")?.getAttribute("d");
};

describe("TileOutlineLayer", () => {
  it("draws every side of a tile on its own", () => {
    expect(outlineOf("1,2")).toBe("M10 20h10M10 30h10M10 20v10M20 20v10");
  });

  it("draws no line between two tiles that are both inside", () => {
    expect(outlineOf("1,2", "2,2")).toBe("M10 20h10M10 30h10M10 20v10M20 20h10M20 30h10M30 20v10");
  });

  it("never takes a pointer event from the tiles underneath", () => {
    outlineOf("1,2");

    expect(screen.getByTestId("tile-outline")).toHaveStyle({ pointerEvents: "none" });
  });
});
