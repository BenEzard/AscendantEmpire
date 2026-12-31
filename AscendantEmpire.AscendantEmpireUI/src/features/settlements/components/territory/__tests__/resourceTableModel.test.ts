import type { PlayerMapResource } from "@/features/map/api/playerMapResourceApi";
import type { TerritoryTile, TerritoryYields } from "@/features/settlements/api/settlementTerritoryApi";

import { buildResourceTable } from "../resourceTableModel";

const NO_YIELDS: TerritoryYields = { forage: null, hunt: null, fish: null, fodder: null, wood: null, stone: null, bone: null, isEstimated: false };

function tile(offsetX: number, offsetY: number, overrides: Partial<TerritoryTile> = {}): TerritoryTile {
  return {
    x: 10 + offsetX,
    y: 10 + offsetY,
    offsetX,
    offsetY,
    isTerritory: true,
    isExplored: true,
    isObserved: false,
    biomeType: "Grassland",
    geographyType: "Flat",
    rivers: null,
    ownerPlayerId: 2,
    isOccupied: false,
    structures: [],
    yields: NO_YIELDS,
    ...overrides,
  };
}

function resource(overrides: Partial<PlayerMapResource>): PlayerMapResource {
  return {
    x: 10,
    y: 10,
    slot: 1,
    mapResourceTypeId: 1,
    code: "berries",
    displayName: "Berries",
    iconPath: "/berries.png",
    requiredTechnologyName: null,
    isObserved: true,
    estimatedQuantity: 30,
    assetAmounts: [],
    ...overrides,
  };
}

describe("buildResourceTable", () => {
  /** The ring is ground the settlement could take, not ground it works, so it has no row. */
  it("gives a row to each territory tile and none to the ring", () => {
    const table = buildResourceTable([tile(0, 0), tile(1, 0), tile(2, 0, { isTerritory: false })], []);

    expect(table.rows.map((row) => row.tileKey)).toEqual(["10,10", "11,10"]);
  });

  /** One header per resource across every row, so a figure always sits under the same icon, and only for resources some tile has. */
  it("makes a column for each resource any territory tile has, leaving others out", () => {
    const table = buildResourceTable([tile(0, 0, { yields: { ...NO_YIELDS, forage: 400 } }), tile(1, 0, { yields: { ...NO_YIELDS, wood: 4 } })], []);

    expect(table.columns.map((column) => column.name)).toEqual(["Forage", "Wood"]);
    expect(table.rows[0].cells.get("yield:wood")).toBeUndefined();
  });

  it("adds a column for each map resource, after the biome's own", () => {
    const table = buildResourceTable([tile(0, 0, { yields: { ...NO_YIELDS, forage: 400 } })], [resource({})]);

    expect(table.columns.map((column) => column.name)).toEqual(["Forage", "Berries"]);
    expect(table.rows[0].cells.get("mapResource:berries")).toEqual({ value: 30, isEstimated: true });
  });

  /** A distribution's own figure is held in its assets, so each asset is a column, as the tile toolbar draws it. */
  it("breaks a distribution into its assets", () => {
    const woods = resource({ code: "woods", displayName: "Woods", estimatedQuantity: null, assetAmounts: [{ assetId: 7, displayName: "Oak", iconPath: "/oak.png", estimatedAmount: 50 }] });

    const table = buildResourceTable([tile(0, 0)], [woods]);

    expect(table.columns).toEqual([{ key: "asset:7", name: "Oak", icon: { kind: "asset", src: "/oak.png" } }]);
  });

  it("draws Forage as the apple and Hunt as meat", () => {
    const table = buildResourceTable([tile(0, 0, { yields: { ...NO_YIELDS, forage: 1, hunt: 1 } })], []);

    expect(table.columns.map((column) => column.icon)).toEqual([
      { kind: "image", src: "/resources/food/apple_40px.png" },
      { kind: "image", src: "/resources/food/meat-02_40px.png" },
    ]);
  });

  /** A resource whose type has no image still needs a header, so it asks for a stand-in. */
  it("asks for a stand-in where a map resource has no image", () => {
    const table = buildResourceTable([tile(0, 0, { yields: { ...NO_YIELDS, fish: 1 } })], [resource({ iconPath: null })]);

    expect(table.columns.map((column) => column.icon.kind)).toEqual(["image", "standIn"]);
  });

  it("totals each column, marking the total estimated where any part of it is", () => {
    const table = buildResourceTable(
      [tile(0, 0, { yields: { ...NO_YIELDS, forage: 400 } }), tile(1, 0, { yields: { ...NO_YIELDS, forage: 100, isEstimated: true } })],
      [],
    );

    expect(table.totals.get("yield:forage")).toEqual({ value: 500, isEstimated: true });
  });

  /** An occupied tile cannot be harvested, so it is shown but adds nothing to what the settlement gets. */
  it("keeps an occupied tile's row, flagged, but leaves it out of the total", () => {
    const table = buildResourceTable(
      [tile(0, 0, { yields: { ...NO_YIELDS, forage: 400 } }), tile(1, 0, { isOccupied: true, yields: { ...NO_YIELDS, forage: 100 } })],
      [],
    );

    expect(table.rows.map((row) => row.isOccupied)).toEqual([false, true]);
    expect(table.totals.get("yield:forage")).toEqual({ value: 400, isEstimated: false });
  });

  it("counts a tile with an enemy force on it as occupied", () => {
    const table = buildResourceTable(
      [tile(0, 0, { yields: { ...NO_YIELDS, forage: 400 } }), tile(1, 0, { yields: { ...NO_YIELDS, forage: 100 } })],
      [],
      new Set(["11,10"]),
    );

    expect(table.rows.map((row) => row.isOccupied)).toEqual([false, true]);
    expect(table.totals.get("yield:forage")).toEqual({ value: 400, isEstimated: false });
  });
});
