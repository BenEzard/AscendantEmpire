import { render, screen } from "@testing-library/react";

import type { PlayerBattleMapTile } from "@/features/game/api/playerBattleMapApi";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import BattleTilePreview from "../BattleTilePreview";

const BIOMES: BattleMapBiome[] = [{ battleMapBiomeType: "Forest", name: "Forest", mapEditorHtmlColor: "#066114", mapEditorIcon: null }];
const TILES: PlayerBattleMapTile[] = [
  { x: 5, y: 5, biomeTypeId: "Forest", battleMapBiomeTypeId: "Forest", altitudeLevel: 4, hasTree: true },
  { x: 6, y: 5, biomeTypeId: "Forest", battleMapBiomeTypeId: "Forest", altitudeLevel: 0, hasTree: false },
  { x: 7, y: 5, biomeTypeId: null, battleMapBiomeTypeId: null, altitudeLevel: null, hasTree: null },
];

describe("BattleTilePreview", () => {
  it("draws the ground, height and tree of the tile, and its cliffs against the tiles beside it", () => {
    const { container } = render(<BattleTilePreview position={{ x: 5, y: 5 }} tiles={TILES} biomes={BIOMES} sizePx={72} />);

    expect(screen.getByTitle("Forest, height 4")).toHaveStyle({ background: "#066114" });
    expect(screen.getByTestId("height-numbers").textContent).toBe("4");
    expect(container.querySelectorAll('[data-tree="Forest"]')).toHaveLength(1);
    expect(container.querySelector("[data-cliff]")).toBeInTheDocument();
  });

  it("gives away nothing about an unexplored tile", () => {
    const { container } = render(<BattleTilePreview position={{ x: 7, y: 5 }} tiles={TILES} biomes={BIOMES} sizePx={72} />);

    expect(screen.getByTitle("Unexplored")).toBeInTheDocument();
    expect(screen.getByTestId("height-numbers").textContent).toBe("");
    expect(container.querySelector("[data-tree]")).not.toBeInTheDocument();
  });
});
