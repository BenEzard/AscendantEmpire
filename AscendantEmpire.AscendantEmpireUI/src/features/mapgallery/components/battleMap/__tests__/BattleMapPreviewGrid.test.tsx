// The parts of the preview grid that BattleMapView's own tests don't reach.

import { render, screen } from "@testing-library/react";

import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import type { BattleMapPreviewTile } from "../../../api/battleMapPreviewApi";
import BattleMapPreviewGrid from "../BattleMapPreviewGrid";

const CATALOGUE: BattleMapBiome[] = [
  { battleMapBiomeType: "Grassland", name: "Grassland", mapEditorHtmlColor: "#98c760", mapEditorIcon: null },
  { battleMapBiomeType: "Marsh", name: "Marsh", mapEditorHtmlColor: "#6f9a6a", mapEditorIcon: "Reeds" },
];

const TILES: BattleMapPreviewTile[] = [
  { x: 0, y: 0, altitudeLevel: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Marsh" },
  { x: 1, y: 0, altitudeLevel: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Grassland" },
];

describe("BattleMapPreviewGrid", () => {
  beforeEach(() => {
    render(<BattleMapPreviewGrid size={2} tiles={TILES} biomes={CATALOGUE} showNumbers={false} showLegend={false} onTileClick={vi.fn()} />);
  });

  it("outlines the gameplay area without taking clicks from the tiles inside it", () => {
    expect(screen.getByTestId("gameplay-area")).toHaveStyle({ top: "100px", right: "100px", bottom: "100px", left: "100px", pointerEvents: "none" });
  });

  it("fills each tile from the catalogue, and textures only those whose biome has an icon", () => {
    expect(screen.getByTitle("(0, 0); Marsh, height 0")).toHaveStyle({ background: "#6f9a6a" });

    const textures = [...screen.getByTestId("biome-texture-layer").querySelectorAll("rect[data-texture]")];

    expect(textures.map((texture) => [texture.getAttribute("data-texture"), texture.getAttribute("x")])).toEqual([["Reeds", "0"]]);
  });
});
