import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import type { ObservedForceDto } from "@/features/map/api/playerCampaignMapApi";
import type { PlayerMapResource } from "@/features/map/api/playerMapResourceApi";
import type { SettlementTerritory, TerritoryTile } from "@/features/settlements/api/settlementTerritoryApi";
import type { Biome } from "@/types/map/Biome";

import TerritoryGrid from "../TerritoryGrid";
import type { ExpansionPick } from "../expansionOrder";

const GRASSLAND = { biomeType: "Grassland", name: "Grassland", mapEditorHtmlColor: "#7cb342" } as Biome;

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
    yields: null,
    ...overrides,
  };
}

function renderGrid(tiles: TerritoryTile[], mapResources: PlayerMapResource[] = []) {
  const territory: SettlementTerritory = { settlementId: 1, originX: 10, originY: 10, tiles };

  render(<TerritoryGrid territory={territory} biomes={[GRASSLAND]} geographies={[]} mapResources={mapResources} playerId={2} tileSizePx={50} />);
}

function tileAt(offset: string): HTMLElement {
  return screen.getAllByTestId("territory-tile").find((element) => element.dataset.offset === offset)!;
}

/** Hovers a tile and reads the shared tooltip it raises. */
async function hoverText(offset: string): Promise<string> {
  await userEvent.hover(tileAt(offset).firstElementChild!);

  return screen.getByRole("tooltip").textContent ?? "";
}

describe("TerritoryGrid", () => {
  /** The grid is laid out by offset, so a territory that is not a square draws only the tiles it has. */
  it("draws one box per tile, placed by its offset", () => {
    renderGrid([tile(-1, 0), tile(0, 0), tile(1, 1, { isTerritory: false })]);

    expect(screen.getAllByTestId("territory-tile")).toHaveLength(3);
    expect(tileAt("1,1").style.left).toBe("100px");
    expect(tileAt("1,1").style.top).toBe("50px");
  });

  it("colours an explored tile by its biome and leaves unexplored ground as fog", async () => {
    renderGrid([tile(0, 0), tile(1, 0, { isTerritory: false, isExplored: false, biomeType: null })]);

    expect(tileAt("0,0").style.background).toBe("rgb(124, 179, 66)");
    expect(await hoverText("1,0")).toBe("Unexplored");
  });

  /** The shared tooltip rather than the browser's own title, so it looks like every other hover in the game. */
  it("describes a tile in the shared tooltip, not a browser title", async () => {
    renderGrid([tile(0, 0)]);

    expect(tileAt("0,0")).not.toHaveAttribute("title");
    expect(await hoverText("0,0")).toContain("Grassland");
  });

  /** The page turns them off while the Resources section is folded away, so the hover text only shows beside the table it explains. */
  it("raises no tooltip when tile tooltips are turned off", async () => {
    render(<TerritoryGrid territory={{ settlementId: 1, originX: 10, originY: 10, tiles: [tile(0, 0)] }} biomes={[GRASSLAND]} geographies={[]} playerId={2} showTileTooltips={false} />);

    await userEvent.hover(tileAt("0,0").firstElementChild!);

    expect(screen.queryByRole("tooltip")).not.toBeInTheDocument();
  });

  /** The ring is not the settlement's to choose, and its own tile always holds 1, so only its other tiles are buttons. A keyboard reaches them like any other. */
  it("makes a button of only the settlement's territory tiles other than its own", async () => {
    const onTileClick = vi.fn();
    const tiles = [tile(0, 0), tile(1, 0), tile(2, 0, { isTerritory: false })];
    render(<TerritoryGrid territory={{ settlementId: 1, originX: 10, originY: 10, tiles }} biomes={[GRASSLAND]} geographies={[]} playerId={2} onTileClick={onTileClick} />);

    expect(screen.getAllByRole("button").map((button) => button.getAttribute("aria-label"))).toEqual(["Tile 11, 10"]);

    await userEvent.tab();
    await userEvent.keyboard("{Enter}");

    expect(onTileClick.mock.calls.map(([clicked]) => `${clicked.x},${clicked.y}`)).toEqual(["11,10"]);
  });

  it("marks the player's tiles with a number, the game's with a ring and excluded ones with a cross, and gives coordinates when asked", () => {
    const tiles = [tile(0, 0), tile(1, 0), tile(0, 1)];
    const picks: ExpansionPick[] = [
      { tileKey: "10,10", x: 10, y: 10, selection: "Player", number: 1, isOccupied: false, status: "Harvested" },
      { tileKey: "11,10", x: 11, y: 10, selection: "Auto", number: null, isOccupied: false, status: "Harvested" },
      { tileKey: "10,11", x: 10, y: 11, selection: "Excluded", number: null, isOccupied: false, status: "Planned" },
    ];
    render(
      <TerritoryGrid
        territory={{ settlementId: 1, originX: 10, originY: 10, tiles }}
        biomes={[GRASSLAND]}
        geographies={[]}
        playerId={2}
        pickByTileKey={new Map(picks.map((pick) => [pick.tileKey, pick]))}
        showCoordinates
      />,
    );

    expect(tileAt("0,0").querySelector("[data-testid='territory-tile-number']")?.textContent).toBe("1");
    expect(tileAt("1,0").querySelector("[data-testid='territory-tile-number']")).toBeNull();
    expect(tileAt("1,0").querySelector("[data-testid='territory-tile-auto']")).not.toBeNull();
    expect(tileAt("0,1").querySelector("[data-testid='territory-tile-excluded']")).not.toBeNull();
    expect(tileAt("1,0").querySelector("[data-testid='territory-tile-coordinates']")?.textContent).toBe("11, 10");
  });

  /** The boundary already says which tiles are the settlement's, so the hover text does not repeat it. */
  it("leaves whether a tile is territory out of its hover text", async () => {
    renderGrid([tile(0, 0), tile(1, 0, { isTerritory: false, isObserved: true })]);

    expect(await hoverText("0,0")).toBe("Grassland");
    await userEvent.unhover(tileAt("0,0").firstElementChild!);
    expect(await hoverText("1,0")).toBe("Grassland");
  });

  /** An estimate is marked, as the tile toolbar marks one, because out of sight on wild land the player cannot know what has been taken. */
  /** In the map UI's compact form, as the tile toolbar gives them, so one figure never reads differently in two places. */
  it("gives a tile's yields in its hover text, compacted, and tilded when they are estimated", async () => {
    renderGrid([
      tile(0, 0, { yields: { forage: 3_400, hunt: null, fish: null, fodder: null, wood: 4, stone: null, bone: null, isEstimated: false } }),
      tile(1, 0, { isTerritory: false, yields: { forage: 3_400, hunt: null, fish: null, fodder: null, wood: null, stone: null, bone: null, isEstimated: true } }),
    ]);

    expect(await hoverText("0,0")).toContain("Yields: Forage 3.4k, Wood 4");
    await userEvent.unhover(tileAt("0,0").firstElementChild!);
    expect(await hoverText("1,0")).toContain("Forage ~3.4k");
  });

  /** The tile draws no text of its own: everything it says is in the hover text, so the grid reads as a map. */
  it("writes no text on the tile itself", () => {
    renderGrid([tile(0, 0, { yields: { forage: 400, hunt: null, fish: null, fodder: null, wood: 4, stone: null, bone: null, isEstimated: false } })]);

    expect(tileAt("0,0").textContent).toBe("");
  });

  /** Map resources come from the player's own discoveries and are matched to a tile by its world coordinates, not its offset. */
  it("names the map resources the player has found on a tile", async () => {
    renderGrid([tile(0, 0)], [{ x: 10, y: 10, slot: 1, code: "berries", displayName: "Berries", iconPath: "/berries.png", estimatedQuantity: 1_250 } as PlayerMapResource]);

    expect(await hoverText("0,0")).toContain("Berries (~1.2k)");
  });

  /** Drawn in the campaign map's resource corner, bottom right, so a resource reads the same in both places. */
  it("draws map resources in the campaign map's corner, in slot order", () => {
    renderGrid(
      [tile(0, 0)],
      [
        { x: 10, y: 10, slot: 2, displayName: "Copper", iconPath: "/copper.png" } as PlayerMapResource,
        { x: 10, y: 10, slot: 1, displayName: "Berries", iconPath: "/berries.png" } as PlayerMapResource,
      ],
    );

    const images = tileAt("0,0").querySelectorAll(".tile-map-resources img");

    expect(Array.from(images).map((image) => image.getAttribute("src"))).toEqual(["/berries.png", "/copper.png"]);
  });

  /** Another player's ground in the ring is what the player cannot simply take, so it is marked. */
  it("washes an occupied tile red and leaves others clear", () => {
    renderGrid([tile(0, 0, { isOccupied: true }), tile(1, 0)]);

    expect(tileAt("0,0").querySelector("[data-testid='territory-occupied-wash']")).not.toBeNull();
    expect(tileAt("1,0").querySelector("[data-testid='territory-occupied-wash']")).toBeNull();
  });

  /** Nothing yet writes the tile's own occupation, so an enemy standing on territory is what marks it occupied; on the ring it is only drawn. */
  it("draws an enemy force with its health bar on its tile, and washes a territory tile it stands on red", () => {
    const enemy = { unitTemplateId: 5, healthyTroops: 6, injuredTroops: 2, initialStrength: 10 } as ObservedForceDto;
    const territory: SettlementTerritory = {
      settlementId: 1,
      originX: 10,
      originY: 10,
      tiles: [tile(0, 0), tile(1, 0, { isTerritory: false }), tile(2, 0)],
    };

    render(
      <TerritoryGrid
        territory={territory}
        biomes={[GRASSLAND]}
        geographies={[]}
        enemyForceByTileKey={new Map([["10,10", enemy], ["11,10", enemy]])}
        unitImageSrcByUnitTemplateId={new Map([[5, "/spear.png"]])}
        playerId={2}
        tileSizePx={50}
      />,
    );

    expect(tileAt("0,0").querySelector("[data-testid='territory-enemy-unit']")).toHaveAttribute("src", "/spear.png");
    expect(tileAt("0,0").querySelector(".observed-force__health-fill--healthy")).toHaveStyle({ width: "60%" });
    expect(tileAt("0,0").querySelector("[data-testid='territory-occupied-wash']")).not.toBeNull();
    expect(tileAt("1,0").querySelector("[data-testid='territory-enemy-unit']")).not.toBeNull();
    expect(tileAt("1,0").querySelector("[data-testid='territory-occupied-wash']")).toBeNull();
    expect(tileAt("2,0").querySelector("[data-testid='territory-enemy-unit']")).toBeNull();
  });

  it("hatches a tile held by another player", () => {
    renderGrid([tile(0, 0), tile(1, 0, { isTerritory: false, isObserved: true, ownerPlayerId: 3 })]);

    expect(screen.getAllByTestId("territory-rival-hatch")).toHaveLength(1);
  });

  it("names the faction that owns a rival's tile in its tooltip", async () => {
    render(
      <TerritoryGrid
        territory={{ settlementId: 1, originX: 10, originY: 10, tiles: [tile(0, 0, { isTerritory: false, isObserved: true, ownerPlayerId: 3 })] }}
        biomes={[GRASSLAND]}
        geographies={[]}
        playerId={2}
        factionNameByPlayerId={new Map([[3, "The Northmarch"]])}
      />,
    );

    expect(await hoverText("0,0")).toContain("Owned by The Northmarch");
  });

  it("says an unknown people owns a tile whose owner the player has not met", async () => {
    renderGrid([tile(0, 0, { isTerritory: false, isObserved: true, ownerPlayerId: 3 })]);

    expect(await hoverText("0,0")).toContain("Owned by An Unknown People");
  });

  /** Under the dimming, a ring tile darkens to the line's own shade and the grid vanishes outside the boundary. */
  it("draws each tile's outline over the ring's dimming", () => {
    renderGrid([tile(0, 0, { isTerritory: false })]);

    const ringTile = tileAt("0,0");

    expect(ringTile.lastElementChild).toHaveAttribute("data-testid", "territory-tile-outline");
  });

  it("reports the tile the mouse moves onto, and clears it as the mouse leaves", async () => {
    const onTileHover = vi.fn();
    render(
      <TerritoryGrid territory={{ settlementId: 1, originX: 10, originY: 10, tiles: [tile(0, 0)] }} biomes={[GRASSLAND]} geographies={[]} playerId={2} onTileHover={onTileHover} />,
    );

    await userEvent.hover(tileAt("0,0"));
    await userEvent.unhover(tileAt("0,0"));

    expect(onTileHover.mock.calls.map(([hovered]) => (hovered == null ? null : `${hovered.x},${hovered.y}`))).toEqual(["10,10", null]);
  });

  it("draws the settlement's boundary", () => {
    renderGrid([tile(0, 0), tile(1, 0, { isTerritory: false })]);

    expect(screen.getByTestId("territory-boundary")).toBeInTheDocument();
  });
});
