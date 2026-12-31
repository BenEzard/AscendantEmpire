import { render, screen } from "@testing-library/react";

import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import BattleMapLegend from "../BattleMapLegend";

const CATALOGUE: BattleMapBiome[] = [
  { battleMapBiomeType: "Grassland", name: "Grassland", mapEditorHtmlColor: "#98c760", mapEditorIcon: null },
  { battleMapBiomeType: "Marsh", name: "Marsh", mapEditorHtmlColor: "#6f9a6a", mapEditorIcon: "Reeds" },
  { battleMapBiomeType: "Thicket", name: "Thicket", mapEditorHtmlColor: "#6b5a40", mapEditorIcon: "Hatch" },
];

const SUBSETS = Array.from({ length: 2 ** CATALOGUE.length }, (_, mask) => CATALOGUE.filter((_, index) => mask & (1 << index)));

describe("BattleMapLegend", () => {
  it.each(SUBSETS.map((present) => [present.map((biome) => biome.name).join(", ") || "nothing", present] as const))(
    "lists only the explored biomes once each, in catalogue order, with their textures: %s",
    (_, present) => {
      const explored = [...present, ...present].reverse().map((biome) => ({ battleMapBiomeTypeId: biome.battleMapBiomeType }));
      render(<BattleMapLegend tiles={[{ battleMapBiomeTypeId: null }, ...explored]} biomes={CATALOGUE} />);

      const items = screen.queryAllByRole("listitem");

      expect(items.map((item) => item.textContent)).toEqual(present.map((biome) => biome.name));
      expect(items.map((item) => item.querySelector("[data-texture]")?.getAttribute("data-texture") ?? null)).toEqual(
        present.map((biome) => biome.mapEditorIcon),
      );
      expect(screen.queryAllByText("No ground explored.")).toHaveLength(present.length === 0 ? 1 : 0);
    },
  );
});
