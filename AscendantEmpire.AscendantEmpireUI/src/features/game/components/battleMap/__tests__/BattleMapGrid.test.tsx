import { fireEvent, render, screen, within } from "@testing-library/react";

import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import BattleMapGrid, { type BattleMapGridTile, type BattleMapGridUnit } from "../BattleMapGrid";

const SIZE = 6;

const TILES: BattleMapGridTile[] = Array.from({ length: SIZE * SIZE }, (_, index) => ({
  x: index % SIZE,
  y: Math.floor(index / SIZE),
  altitudeLevel: 0,
  biomeTypeId: "Grassland" as const,
  battleMapBiomeTypeId: "Grassland" as const,
}));

const UNEXPLORED = { biomeTypeId: null, battleMapBiomeTypeId: null, altitudeLevel: null, hasTree: null };

const CATALOGUE: BattleMapBiome[] = [
  { battleMapBiomeType: "Grassland", name: "Grassland", mapEditorHtmlColor: "#98c760", mapEditorIcon: null },
  { battleMapBiomeType: "Forest", name: "Forest", mapEditorHtmlColor: "#066114", mapEditorIcon: null },
  { battleMapBiomeType: "Marsh", name: "Marsh", mapEditorHtmlColor: "#6f9a6a", mapEditorIcon: "Reeds" },
  { battleMapBiomeType: "Thicket", name: "Thicket", mapEditorHtmlColor: "#6b5a40", mapEditorIcon: "Hatch" },
];

const unit = (overrides: Partial<BattleMapGridUnit>): BattleMapGridUnit => ({
  id: 7,
  x: 2,
  y: 1,
  unitTemplateId: 1,
  healthyTroops: 40,
  injuredTroops: 0,
  initialStrength: 50,
  label: "Settler",
  ...overrides,
});

const fogStates = (container: HTMLElement) => [...container.querySelectorAll("[data-fog]")].map((tile) => tile.getAttribute("data-fog"));

describe("BattleMapGrid", () => {
  it("outlines the gameplay area, leaving out the two tiles on each side that belong to the neighbours", () => {
    render(<BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} />);

    expect(screen.getByTestId("gameplay-area")).toHaveStyle({ position: "absolute", top: "100px", right: "100px", bottom: "100px", left: "100px" });
  });

  it("never takes a pointer event from the tiles inside the outline", () => {
    render(<BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} />);

    expect(screen.getByTestId("gameplay-area")).toHaveStyle({ pointerEvents: "none" });
  });

  it("draws no fog without watched tiles", () => {
    const { container } = render(<BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} />);

    expect(fogStates(container)).toEqual([]);
  });

  it("fogs each tile by what is known of it", () => {
    const tiles: BattleMapGridTile[] = [
      { x: 0, y: 0, ...UNEXPLORED },
      { x: 1, y: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Grassland", altitudeLevel: 0 },
      { x: 0, y: 1, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Grassland", altitudeLevel: 0 },
    ];

    const { container } = render(<BattleMapGrid size={2} tiles={tiles} biomes={[]} showNumbers={false} watchedTileKeys={new Set(["0,1"])} />);

    expect(fogStates(container)).toEqual(["unexplored", "unwatched"]);
  });

  it("draws gridlines over the fog on unexplored tiles only", () => {
    const tiles: BattleMapGridTile[] = [
      { x: 0, y: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Grassland", altitudeLevel: 0 },
      { x: 1, y: 0, ...UNEXPLORED },
    ];

    render(<BattleMapGrid size={2} tiles={tiles} biomes={[]} showNumbers={false} watchedTileKeys={new Set()} />);

    const gridlines = screen.getByTestId("unexplored-gridlines");

    expect(gridlines).toHaveAttribute("d", "M50.5 0.5h49v49h-49z");
    expect(screen.getByTestId("fog-layer").lastElementChild).toBe(gridlines);
  });

  it("says nothing about unexplored ground but where it is", () => {
    render(<BattleMapGrid size={2} tiles={[{ x: 1, y: 0, ...UNEXPLORED }]} biomes={[]} showNumbers watchedTileKeys={new Set()} />);

    expect(screen.getByTitle("(1, 0); Unexplored")).toBeInTheDocument();
    expect(screen.getByTestId("height-numbers").querySelectorAll("text")).toHaveLength(0);
  });

  it("writes the heights over the trees", () => {
    const tiles: BattleMapGridTile[] = [{ x: 0, y: 0, biomeTypeId: "Forest", battleMapBiomeTypeId: "Forest", altitudeLevel: 2, hasTree: true }];
    render(<BattleMapGrid size={1} tiles={tiles} biomes={[]} showNumbers />);

    const order = screen.getByTestId("tree-layer").compareDocumentPosition(screen.getByTestId("height-numbers"));

    expect(order & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.getByText("2")).toBeInTheDocument();
  });

  it("fills and names a sub-biome tile from the battle-map catalogue", () => {
    const tiles: BattleMapGridTile[] = [{ x: 0, y: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Marsh", altitudeLevel: 3 }];
    render(<BattleMapGrid size={1} tiles={tiles} biomes={CATALOGUE} showNumbers={false} />);

    expect(screen.getByTitle("(0, 0); Marsh, height 3")).toHaveStyle({ background: "#6f9a6a" });
  });

  it("still draws unexplored tiles as fog, with no texture", () => {
    const { container } = render(<BattleMapGrid size={1} tiles={[{ x: 0, y: 0, ...UNEXPLORED }]} biomes={CATALOGUE} showNumbers={false} watchedTileKeys={new Set()} />);

    expect(fogStates(container)).toEqual(["unexplored"]);
    expect(container.querySelectorAll("[data-texture]")).toHaveLength(0);
  });

  it("textures a tile whose biome has an icon, and leaves a plain one bare", () => {
    const tiles: BattleMapGridTile[] = [
      { x: 0, y: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Marsh", altitudeLevel: 0 },
      { x: 1, y: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Grassland", altitudeLevel: 0 },
    ];
    render(<BattleMapGrid size={2} tiles={tiles} biomes={CATALOGUE} showNumbers={false} />);

    const textures = [...screen.getByTestId("biome-texture-layer").querySelectorAll("rect[data-texture]")];

    expect(textures.map((texture) => [texture.getAttribute("data-texture"), texture.getAttribute("x"), texture.getAttribute("width")])).toEqual([["Reeds", "0", "50"]]);
  });

  it("draws a row of like textured tiles as one rectangle from one shared pattern", () => {
    const tiles: BattleMapGridTile[] = [0, 1, 2].map((x) => ({ x, y: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Marsh", altitudeLevel: 0 }));
    render(<BattleMapGrid size={3} tiles={tiles} biomes={CATALOGUE} showNumbers={false} />);

    const layer = screen.getByTestId("biome-texture-layer");

    expect(layer.querySelectorAll("rect[data-texture]")).toHaveLength(1);
    expect(layer.querySelector("rect[data-texture]")).toHaveAttribute("width", "150");
    expect(layer.querySelectorAll("pattern")).toHaveLength(1);
  });

  it("chooses a tree by the tile's campaign family, so a Thicket under Forest still grows forest trees", () => {
    const tiles: BattleMapGridTile[] = [{ x: 0, y: 0, biomeTypeId: "Forest", battleMapBiomeTypeId: "Thicket", altitudeLevel: 0, hasTree: true }];
    const { container } = render(<BattleMapGrid size={1} tiles={tiles} biomes={CATALOGUE} showNumbers={false} />);

    expect(container.querySelector("[data-tree]")).toHaveAttribute("data-tree", "Forest");
  });

  it("lists in the legend each biome on the explored tiles, in catalogue order", () => {
    const tiles: BattleMapGridTile[] = [
      { x: 0, y: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Marsh", altitudeLevel: 0 },
      { x: 1, y: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Grassland", altitudeLevel: 0 },
      { x: 0, y: 1, ...UNEXPLORED },
      { x: 1, y: 1, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Marsh", altitudeLevel: 0 },
    ];
    render(<BattleMapGrid size={2} tiles={tiles} biomes={CATALOGUE} showNumbers={false} showLegend />);

    const list =screen.getByRole("list", { name: "Biomes on this map" });

    expect(within(list).getAllByRole("listitem").map((item) => item.textContent)).toEqual(["Grassland", "Marsh"]);
    expect(list.querySelector("[data-texture]")).toHaveAttribute("data-texture", "Reeds");
  });

  it("draws a tree only where one stands", () => {
    const tiles: BattleMapGridTile[] = [true, false, null].map((hasTree, x) => ({ x, y: 0, biomeTypeId: "Forest", battleMapBiomeTypeId: "Forest", altitudeLevel: 0, hasTree }));

    const { container } = render(<BattleMapGrid size={3} tiles={tiles} biomes={[]} showNumbers={false} />);

    expect(container.querySelectorAll("[data-tree]")).toHaveLength(1);
  });

  it("reports a click on the ground", () => {
    const onTileClick = vi.fn();
    render(<BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} onTileClick={onTileClick} />);

    fireEvent.click(screen.getByTitle(/^\(2, 1\);/));

    expect(onTileClick).toHaveBeenCalledExactlyOnceWith(2, 1);
  });

  it("reports holding the ground, and not the click that ends the hold", () => {
    vi.useFakeTimers();

    try {
      const onTileClick = vi.fn();
      const onTileHold = vi.fn();
      render(<BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} onTileClick={onTileClick} onTileHold={onTileHold} />);
      const tile = screen.getByTitle(/^\(2, 1\);/);

      fireEvent.pointerDown(tile, { button: 0 });
      vi.advanceTimersByTime(400);
      fireEvent.pointerUp(tile);
      fireEvent.click(tile);

      expect(onTileHold).toHaveBeenCalledExactlyOnceWith(2, 1);
      expect(onTileClick).not.toHaveBeenCalled();

      fireEvent.pointerDown(tile, { button: 0 });
      fireEvent.pointerUp(tile);
      fireEvent.click(tile);
      vi.advanceTimersByTime(400);

      expect(onTileHold).toHaveBeenCalledOnce();
      expect(onTileClick).toHaveBeenCalledExactlyOnceWith(2, 1);
    } finally {
      vi.useRealTimers();
    }
  });

  it("reports a click on a Unit, and not on the ground beneath it", () => {
    const onTileClick = vi.fn();
    const onUnitClick = vi.fn();
    render(<BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} units={[unit({})]} onTileClick={onTileClick} onUnitClick={onUnitClick} />);

    fireEvent.click(screen.getByRole("button", { name: "Settler" }));

    expect(onUnitClick).toHaveBeenCalledExactlyOnceWith(7);
    expect(onTileClick).not.toHaveBeenCalled();
  });

  it("marks the selected Units", () => {
    const units = [unit({ id: 7, label: "First" }), unit({ id: 8, x: 3, label: "Second" })];
    render(<BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} units={units} selectedUnitIds={new Set([8])} />);

    expect(screen.getByRole("button", { name: "First" })).toHaveAttribute("aria-pressed", "false");
    expect(screen.getByRole("button", { name: "Second" })).toHaveAttribute("aria-pressed", "true");
  });

  it.each([
    ["first", 40, 10],
    ["last", 10, 40],
  ])("draws Units on one tile as one marker, with the image of the one with most healthy troops when it comes %s", (_, settlers, spearmen) => {
    const onUnitClick = vi.fn();
    const units = [
      unit({ id: 7, unitTemplateId: 1, healthyTroops: settlers, label: "Settler" }),
      unit({ id: 8, unitTemplateId: 2, healthyTroops: spearmen, injuredTroops: 50, initialStrength: 150, label: "Spearman" }),
    ];
    const images = new Map([
      [1, "settler.png"],
      [2, "spearman.png"],
    ]);
    render(
      <BattleMapGrid
        size={SIZE}
        tiles={TILES}
        biomes={[]}
        showNumbers={false}
        units={units}
        selectedUnitIds={new Set([7, 8])}
        unitImageSrcByUnitTemplateId={images}
        onUnitClick={onUnitClick}
      />,
    );
    const isSettlerStrongest = settlers > spearmen;

    const marker = screen.getByRole("button", { name: isSettlerStrongest ? "Settler; Spearman" : "Spearman; Settler" });
    fireEvent.click(marker);

    expect(screen.getAllByRole("button")).toEqual([marker]);
    expect([...marker.querySelectorAll("img")].map((image) => image.getAttribute("src"))).toEqual([isSettlerStrongest ? "settler.png" : "spearman.png"]);
    expect(marker.querySelector(".observed-force__health-fill--healthy")).toHaveStyle({ width: "25%" });
    expect(marker).toHaveAttribute("aria-pressed", "true");
    expect(onUnitClick).toHaveBeenCalledExactlyOnceWith(isSettlerStrongest ? 7 : 8);
  });

  it("draws a Unit whose image is not known", () => {
    const units = [unit({ id: 7, label: "Known" }), unit({ id: 8, x: 3, unitTemplateId: 2, label: "Unknown" })];
    render(<BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} units={units} unitImageSrcByUnitTemplateId={new Map([[1, "settler.png"]])} />);

    const known = screen.getByRole("button", { name: "Known" });
    const unknown = screen.getByRole("button", { name: "Unknown" });

    expect(known.querySelector("img")).toHaveAttribute("src", "settler.png");
    expect(known.querySelector("svg")).toBeNull();
    expect(unknown.querySelector("svg.observed-force__image")).toBeInTheDocument();
    expect(unknown.querySelector(".observed-force__health-bar")).toBeInTheDocument();
  });

  it("scrolls to the initial Unit once", () => {
    const scrollIntoView = vi.fn();
    Element.prototype.scrollIntoView = scrollIntoView;

    const grid = (x: number) => <BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} units={[unit({ id: 6, x: 0, label: "Other" }), unit({ x })]} initialUnitId={7} />;
    const { rerender } = render(grid(2));

    expect(scrollIntoView).toHaveBeenCalledExactlyOnceWith({ block: "center", inline: "center" });
    expect(scrollIntoView.mock.contexts[0]).toBe(screen.getByRole("button", { name: "Settler" }));

    rerender(grid(4));

    expect(scrollIntoView).toHaveBeenCalledOnce();
  });
});
