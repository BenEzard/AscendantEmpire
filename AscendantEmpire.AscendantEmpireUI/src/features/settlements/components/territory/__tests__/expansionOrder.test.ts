import type { TerritoryTile } from "@/features/settlements/api/settlementTerritoryApi";

import { buildExpansionOrder, togglePick } from "../expansionOrder";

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

const SETTLEMENT = tile(0, 0);
const EAST = tile(1, 0);
const SOUTH = tile(0, 1);
const WEST = tile(-1, 0);
const RING = tile(2, 0, { isTerritory: false });
const TILES = [SETTLEMENT, EAST, SOUTH, WEST, RING];

function numbersOf(picks: readonly string[]): string[] {
  return buildExpansionOrder(TILES, picks).map((pick) => `${pick.number}:${pick.tileKey}`);
}

describe("expansionOrder", () => {
  it("numbers the settlement's own tile 1 before anything is picked", () => {
    expect(numbersOf([])).toEqual(["1:10,10"]);
  });

  it("numbers picks after the settlement's tile in the order they were clicked", () => {
    const picks = togglePick(togglePick([], SOUTH), EAST);

    expect(numbersOf(picks)).toEqual(["1:10,10", "2:10,11", "3:11,10"]);
  });

  /** The settlement's tile always holds 1, so clicking it must never take it out or number it again. */
  it("ignores a click on the settlement's own tile", () => {
    const picks = togglePick([], SETTLEMENT);

    expect(picks).toEqual([]);
  });

  /** Only the settlement's own tiles can be put in order; the ring around them is not its to number. */
  it("ignores a click on a ring tile", () => {
    expect(togglePick([], RING)).toEqual([]);
  });

  it("takes a picked tile out when it is clicked again, so the next click reuses its number", () => {
    const picks = togglePick(togglePick([], EAST), EAST);

    expect(numbersOf(picks)).toEqual(["1:10,10"]);
    expect(numbersOf(togglePick(picks, SOUTH))).toEqual(["1:10,10", "2:10,11"]);
  });

  /** Each pick follows on from the ones before it, so undoing one in the middle undoes every pick after it too. */
  it("takes out a middle pick and every pick after it", () => {
    const picks = togglePick(togglePick(togglePick(togglePick([], EAST), SOUTH), WEST), SOUTH);

    expect(numbersOf(picks)).toEqual(["1:10,10", "2:11,10"]);
    expect(numbersOf(togglePick(picks, WEST))).toEqual(["1:10,10", "2:11,10", "3:9,10"]);
  });

  /** Judged as the Resources table judges it: the tile's own flag, or an enemy force seen standing on it. */
  it("marks a numbered tile occupied when it is flagged so or an enemy force stands on it", () => {
    const tiles = [SETTLEMENT, tile(1, 0, { isOccupied: true }), SOUTH, WEST];
    const order = buildExpansionOrder(tiles, ["11,10", "10,11", "9,10"], new Set(["10,11"]));

    expect(order.map((pick) => `${pick.tileKey}:${pick.isOccupied}`)).toEqual(["10,10:false", "11,10:true", "10,11:true", "9,10:false"]);
  });

  /** With nothing stored the settlement's own tile is worked first, and a pick the server has not stored yet is still to be expanded to. */
  it("marks an unstored settlement tile Harvested and an unknown pick Planned", () => {
    const order = buildExpansionOrder(TILES, ["11,10", "10,11"], new Set(), new Map([["10,11", "Harvested"]]));

    expect(order.map((pick) => `${pick.tileKey}:${pick.status}`)).toEqual(["10,10:Harvested", "11,10:Planned", "10,11:Harvested"]);
  });

  /** The harvest writes the own tile's staffing too, so a settlement too sick to work it shows it as the server stored it. */
  it("reads the settlement tile's status from the server when it is stored", () => {
    const order = buildExpansionOrder(TILES, ["11,10"], new Set(), new Map([["10,10", "PartiallyHarvested"]]));

    expect(order.map((pick) => `${pick.tileKey}:${pick.status}`)).toEqual(["10,10:PartiallyHarvested", "11,10:Planned"]);
  });

  /** A tile the territory lost since it was picked has nothing to number, and the rest close up behind it. */
  it("drops a pick whose tile is no longer in the territory", () => {
    expect(numbersOf(["99,99", tileKeyOfTile(WEST)])).toEqual(["1:10,10", "2:9,10"]);
  });
});

function tileKeyOfTile(territoryTile: TerritoryTile): string {
  return `${territoryTile.x},${territoryTile.y}`;
}
