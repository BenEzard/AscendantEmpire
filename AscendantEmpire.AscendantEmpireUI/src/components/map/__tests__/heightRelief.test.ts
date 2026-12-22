// How the height differences between tiles are turned into shapes: which side of an edge is shaded, how thickly, and where a cliff is marked.

import { buildHeightRelief, heightLightening, type HeightBand } from "../heightRelief";

const TILE_PX = 50;

const relief = (altitudes: (number | null)[][]) => buildHeightRelief(altitudes, TILE_PX);

describe("buildHeightRelief", () => {
  it.each<[string, number[][], Omit<HeightBand, "key">]>([
    ["higher to the west", [[1, 0]], { x: 50, y: 0, width: 5, height: 50, shade: "dark" }],
    ["higher to the east", [[0, 1]], { x: 45, y: 0, width: 5, height: 50, shade: "light" }],
    ["higher to the north", [[1], [0]], { x: 0, y: 50, width: 50, height: 5, shade: "dark" }],
    ["higher to the south", [[0], [1]], { x: 0, y: 45, width: 50, height: 5, shade: "light" }],
  ])("shades the lower tile along the shared edge: %s", (_name, altitudes, expected) => {
    const { bands } = relief(altitudes);

    expect(bands).toHaveLength(1);
    expect(bands[0]).toMatchObject(expected);
  });

  it.each([
    [[[2, 0]], 10, 0],
    [[[3, 0]], 15, 1],
    [[[5, -2]], 20, 1],
  ])("draws %j with a band %ipx thick and %i cliffs", (altitudes, thickness, cliffCount) => {
    const { bands, cliffs } = relief(altitudes);

    expect(bands[0].width).toBe(thickness);
    expect(cliffs).toHaveLength(cliffCount);
  });

  it("draws nothing between tiles of the same height", () => {
    expect(relief([[2, 2]])).toEqual({ bands: [], cliffs: [] });
  });

  it("draws nothing against a tile whose height is unknown", () => {
    expect(
      relief([
        [5, null],
        [null, 0],
      ]),
    ).toEqual({ bands: [], cliffs: [] });
  });

  it("still marks the edges between known tiles", () => {
    const { bands, cliffs } = relief([[3, 0, null]]);

    expect(bands.map((band) => band.key)).toEqual(["1,0,west"]);
    expect(cliffs.map((cliff) => cliff.key)).toEqual(["1,0,west"]);
  });

  it("gives every shape its own key where several edges meet", () => {
    const { bands } = relief([
      [5, 0, 5],
      [0, 5, 0],
    ]);

    expect(new Set(bands.map((band) => band.key)).size).toBe(bands.length);
  });
});

describe("heightLightening", () => {
  it.each([
    [-2, 0],
    [0, 0],
    [1, 0.07],
    [5, 0.35],
  ])("lightens altitude %i by %f", (altitude, expected) => {
    expect(heightLightening(altitude)).toBeCloseTo(expected);
  });
});
