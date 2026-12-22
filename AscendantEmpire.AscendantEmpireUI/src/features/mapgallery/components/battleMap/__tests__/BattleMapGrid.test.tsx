import { render, screen } from "@testing-library/react";

import type { BattleMapPreview } from "../../../api/battleMapPreviewApi";
import BattleMapGrid from "../BattleMapGrid";

const SIZE = 6;

const MAP: BattleMapPreview = {
  size: SIZE,
  seed: "1",
  tiles: Array.from({ length: SIZE * SIZE }, (_, index) => ({
    x: index % SIZE,
    y: Math.floor(index / SIZE),
    altitudeLevel: 0,
    biomeTypeId: "Grassland" as const,
  })),
};

describe("BattleMapGrid", () => {
  it("outlines the gameplay area, leaving out the two tiles on each side that belong to the neighbours", () => {
    render(<BattleMapGrid map={MAP} biomes={[]} showNumbers={false} />);

    expect(screen.getByTestId("gameplay-area")).toHaveStyle({ position: "absolute", top: "100px", right: "100px", bottom: "100px", left: "100px" });
  });

  it("never takes a pointer event from the tiles inside the outline", () => {
    render(<BattleMapGrid map={MAP} biomes={[]} showNumbers={false} />);

    expect(screen.getByTestId("gameplay-area")).toHaveStyle({ pointerEvents: "none" });
  });
});
