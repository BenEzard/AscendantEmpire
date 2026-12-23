import { render, screen } from "@testing-library/react";

import TreeLayer, { type StandingTree } from "../TreeLayer";

const renderTrees = (trees: StandingTree[]) => {
  render(<TreeLayer trees={trees} columns={3} rows={2} tileSizePx={50} />);

  return screen.getByTestId("tree-layer");
};

describe("TreeLayer", () => {
  it("draws each wooded biome with its own icon", () => {
    const layer = renderTrees([
      { x: 0, y: 0, biomeType: "Forest" },
      { x: 1, y: 0, biomeType: "Jungle" },
      { x: 2, y: 0, biomeType: "Woodland" },
    ]);

    const trees = [...layer.querySelectorAll("[data-tree]")];

    expect(trees.map((tree) => tree.getAttribute("data-tree"))).toEqual(["Forest", "Jungle", "Woodland"]);
    expect(new Set(trees.map((tree) => tree.innerHTML)).size).toBe(3);
  });

  it("places a tree in the middle of its tile", () => {
    const tree = renderTrees([{ x: 2, y: 1, biomeType: "Forest" }]).querySelector("[data-tree]");

    expect(tree).toHaveAttribute("x", "110");
    expect(tree).toHaveAttribute("y", "60");
    expect(tree).toHaveAttribute("width", "30");
    expect(tree).toHaveAttribute("height", "30");
  });

  it("draws the clusters on open ground in their own colours", () => {
    const layer = renderTrees([
      { x: 0, y: 0, biomeType: "Grassland" },
      { x: 1, y: 0, biomeType: "Tundra" },
      { x: 2, y: 0, biomeType: "Arid" },
    ]);

    const trees = [...layer.querySelectorAll("[data-tree]")];

    expect(trees.map((tree) => tree.getAttribute("data-tree"))).toEqual(["Grassland", "Tundra", "Arid"]);
    expect(new Set(trees.map((tree) => tree.getAttribute("color"))).size).toBe(3);
  });

  it("draws nothing for a biome with no trees", () => {
    expect(renderTrees([{ x: 0, y: 0, biomeType: "Desert" }]).querySelector("[data-tree]")).toBeNull();
  });

  it("never takes a pointer event from the tiles underneath", () => {
    expect(renderTrees([])).toHaveStyle({ pointerEvents: "none" });
  });
});
