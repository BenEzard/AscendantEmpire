import type { TileSelection } from "@/features/settlements/api/settlementExpansionOrderApi";
import type { TerritoryTile } from "@/features/settlements/api/settlementTerritoryApi";

import { EMPTY_PLAN, buildExpansionOrder, chooseTile, isPickableTile, selectionOf, type ExpansionPlan } from "../expansionOrder";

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

function playerPlan(...player: string[]): ExpansionPlan {
  return { ...EMPTY_PLAN, player };
}

function marksOf(plan: ExpansionPlan): string[] {
  return buildExpansionOrder(TILES, plan).map((pick) => `${pick.number ?? pick.selection}:${pick.tileKey}`);
}

describe("expansionOrder", () => {
  /** The ring is not the settlement's, and its own tile is always worked first, so neither offers a choice. */
  it("lets only the settlement's other territory tiles be chosen", () => {
    expect(TILES.filter(isPickableTile)).toEqual([EAST, SOUTH, WEST]);
  });

  it("numbers the player's tiles after the settlement's own, and gives the rest no number", () => {
    expect(marksOf({ player: ["10,11"], auto: ["11,10"], excluded: ["9,10"] })).toEqual(["1:10,10", "2:10,11", "Auto:11,10", "Excluded:9,10"]);
  });

  const SELECTIONS: TileSelection[] = ["Player", "Auto", "Excluded"];
  const OTHERS: ExpansionPlan = { player: ["a", "b"], auto: ["c", "d"], excluded: ["e", "f"] };
  const listOf = { Player: "player", Auto: "auto", Excluded: "excluded" } as const;

  /** The chosen tile sits first in its list, so a move that disturbed its neighbours or left it behind would show. */
  function planWithTileFirstIn(selection: TileSelection): ExpansionPlan {
    return { ...OTHERS, [listOf[selection]]: ["tile", ...OTHERS[listOf[selection]]] };
  }

  /** An excluded tile left to the game was not being worked, so it is only cleared, for the next harvest to pick on merit. */
  it.each(SELECTIONS.flatMap((from) => SELECTIONS.filter((to) => to !== from).map((to) => ({ from, to }))))(
    "moves a tile from $from to the end of $to and leaves every other tile where it was",
    ({ from, to }) => {
      const isCleared = from === "Excluded" && to === "Auto";
      const expected = isCleared ? OTHERS : { ...OTHERS, [listOf[to]]: [...OTHERS[listOf[to]], "tile"] };

      const next = chooseTile(planWithTileFirstIn(from), "tile", to);

      expect(next).toEqual(expected);
      expect(selectionOf(next, "tile")).toBe(to);
    },
  );

  /** The page compares by identity to tell that there is nothing to save. A tile in no list is already the game's. */
  it("returns the same plan when the choice is already made", () => {
    for (const selection of SELECTIONS) {
      const plan = planWithTileFirstIn(selection);

      expect(chooseTile(plan, "tile", selection)).toBe(plan);
    }

    expect(chooseTile(OTHERS, "tile", "Auto")).toBe(OTHERS);
  });

  /** Judged as the Resources table judges it: the tile's own flag, or an enemy force seen standing on it. */
  it("marks a tile occupied when it is flagged so or an enemy force stands on it", () => {
    const tiles = [SETTLEMENT, tile(1, 0, { isOccupied: true }), SOUTH, WEST];
    const order = buildExpansionOrder(tiles, playerPlan("11,10", "10,11", "9,10"), new Set(["10,11"]));

    expect(order.map((pick) => `${pick.tileKey}:${pick.isOccupied}`)).toEqual(["10,10:false", "11,10:true", "10,11:true", "9,10:false"]);
  });

  /** With nothing stored the settlement's own tile is worked first, and a pick the server has not stored yet is still to be expanded to. */
  it("marks an unstored settlement tile Harvested and an unknown pick Planned", () => {
    const order = buildExpansionOrder(TILES, playerPlan("11,10", "10,11"), new Set(), new Map([["10,11", "Harvested"]]));

    expect(order.map((pick) => `${pick.tileKey}:${pick.status}`)).toEqual(["10,10:Harvested", "11,10:Planned", "10,11:Harvested"]);
  });

  /** The harvest writes the own tile's staffing too, so a settlement too sick to work it shows it as the server stored it. */
  it("reads the settlement tile's status from the server when it is stored", () => {
    const order = buildExpansionOrder(TILES, playerPlan("11,10"), new Set(), new Map([["10,10", "PartiallyHarvested"]]));

    expect(order.map((pick) => `${pick.tileKey}:${pick.status}`)).toEqual(["10,10:PartiallyHarvested", "11,10:Planned"]);
  });

  /** A tile the territory lost since it was picked has nothing to number, and the rest close up behind it. */
  it("drops a pick whose tile is no longer in the territory", () => {
    expect(marksOf(playerPlan("99,99", "9,10"))).toEqual(["1:10,10", "2:9,10"]);
  });
});
