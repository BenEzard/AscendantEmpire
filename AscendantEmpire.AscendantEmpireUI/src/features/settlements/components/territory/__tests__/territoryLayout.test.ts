import type { TerritoryTile } from "@/features/settlements/api/settlementTerritoryApi";

import { layoutTerritory, territoryBoundaryStrokes, territoryRiverStrokes } from "../territoryLayout";

function tile(offsetX: number, offsetY: number, overrides: Partial<TerritoryTile> = {}): TerritoryTile {
  return {
    x: 10 + offsetX,
    y: 10 + offsetY,
    offsetX,
    offsetY,
    isTerritory: true,
    isExplored: true,
    isObserved: true,
    biomeType: "Grassland",
    geographyType: "Flat",
    rivers: null,
    ownerPlayerId: 2,
    isOccupied: false,
    structures: [],
    yields: null,
    ...overrides,
  };
}

describe("layoutTerritory", () => {
  /** Offsets run negative around the settlement, so the box has to start from the smallest one rather than from 0. */
  it("places tiles in the smallest box that holds them all", () => {
    const layout = layoutTerritory([tile(-1, -2), tile(1, 0)]);

    expect(layout.columns).toBe(3);
    expect(layout.rows).toBe(3);
    expect(layout.cellOf({ offsetX: -1, offsetY: -2 })).toEqual({ column: 0, row: 0 });
    expect(layout.cellOf({ offsetX: 1, offsetY: 0 })).toEqual({ column: 2, row: 2 });
  });

  it("lays out nothing when there are no tiles", () => {
    const layout = layoutTerritory([]);

    expect(layout.columns).toBe(0);
    expect(layout.rows).toBe(0);
  });
});

describe("territoryBoundaryStrokes", () => {
  /** Two tiles side by side share an edge, which is inside the territory and so is no boundary. */
  it("draws only the sides of territory tiles that face non-territory", () => {
    const tiles = [tile(0, 0), tile(1, 0), tile(2, 0, { isTerritory: false })];

    const strokes = territoryBoundaryStrokes(tiles, layoutTerritory(tiles), 10, "#fff");

    expect(strokes.map((stroke) => stroke.key).sort()).toEqual(["0,0,north", "0,0,south", "0,0,west", "1,0,east", "1,0,north", "1,0,south"]);
  });

  /** An irregular territory has a notch, and the boundary must follow into it. */
  it("follows an irregular shape", () => {
    const tiles = [tile(0, 0), tile(1, 0), tile(0, 1)];

    const strokes = territoryBoundaryStrokes(tiles, layoutTerritory(tiles), 10, "#fff");

    expect(strokes.map((stroke) => stroke.key)).toContain("1,0,south");
    expect(strokes.map((stroke) => stroke.key)).toContain("0,1,east");
  });
});

describe("territoryRiverStrokes", () => {
  /** Both banks report the river they share, and it should be drawn once, not as two lines a pixel apart. */
  it("draws an edge both neighbours report only once", () => {
    const noRiver = { north: "None", east: "None", south: "None", west: "None" } as const;
    const tiles = [tile(0, 0, { rivers: { ...noRiver, east: "Medium" } }), tile(1, 0, { rivers: { ...noRiver, west: "Medium" } })];

    const strokes = territoryRiverStrokes(tiles, layoutTerritory(tiles), 10);

    expect(strokes).toHaveLength(1);
    expect(strokes[0]).toMatchObject({ x1: 10, y1: 0, x2: 10, y2: 10, width: "Medium", edgeId: "10,10,east" });
  });
});
