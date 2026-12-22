import { fireEvent, render, screen } from "@testing-library/react";

import BattleMapGrid, { type BattleMapGridTile, type BattleMapGridUnit } from "../BattleMapGrid";

const SIZE = 6;

const TILES: BattleMapGridTile[] = Array.from({ length: SIZE * SIZE }, (_, index) => ({
  x: index % SIZE,
  y: Math.floor(index / SIZE),
  altitudeLevel: 0,
  biomeTypeId: "Grassland" as const,
}));

const UNEXPLORED = { biomeTypeId: null, altitudeLevel: null, hasTree: null };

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
      { x: 1, y: 0, biomeTypeId: "Grassland", altitudeLevel: 0 },
      { x: 0, y: 1, biomeTypeId: "Grassland", altitudeLevel: 0 },
    ];

    const { container } = render(<BattleMapGrid size={2} tiles={tiles} biomes={[]} showNumbers={false} watchedTileKeys={new Set(["0,1"])} />);

    expect(fogStates(container)).toEqual(["unexplored", "unwatched"]);
  });

  it("says nothing about unexplored ground but where it is", () => {
    render(<BattleMapGrid size={2} tiles={[{ x: 1, y: 0, ...UNEXPLORED }]} biomes={[]} showNumbers watchedTileKeys={new Set()} />);

    expect(screen.getByTitle("(1, 0); Unexplored")).toBeInTheDocument();
    expect(screen.getByTestId("height-numbers").querySelectorAll("text")).toHaveLength(0);
  });

  it("writes the heights over the trees", () => {
    const tiles: BattleMapGridTile[] = [{ x: 0, y: 0, biomeTypeId: "Forest", altitudeLevel: 2, hasTree: true }];
    render(<BattleMapGrid size={1} tiles={tiles} biomes={[]} showNumbers />);

    const order = screen.getByTestId("tree-layer").compareDocumentPosition(screen.getByTestId("height-numbers"));

    expect(order & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.getByText("2")).toBeInTheDocument();
  });

  it("draws a tree only where one stands", () => {
    const tiles: BattleMapGridTile[] = [true, false, null].map((hasTree, x) => ({ x, y: 0, biomeTypeId: "Forest", altitudeLevel: 0, hasTree }));

    const { container } = render(<BattleMapGrid size={3} tiles={tiles} biomes={[]} showNumbers={false} />);

    expect(container.querySelectorAll("[data-tree]")).toHaveLength(1);
  });

  it("reports a click on the ground", () => {
    const onTileClick = vi.fn();
    render(<BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} onTileClick={onTileClick} />);

    fireEvent.click(screen.getByTitle(/^\(2, 1\);/));

    expect(onTileClick).toHaveBeenCalledExactlyOnceWith(2, 1);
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

    const grid = (x: number) => <BattleMapGrid size={SIZE} tiles={TILES} biomes={[]} showNumbers={false} units={[unit({ id: 6, label: "Other" }), unit({ x })]} initialUnitId={7} />;
    const { rerender } = render(grid(2));

    expect(scrollIntoView).toHaveBeenCalledExactlyOnceWith({ block: "center", inline: "center" });
    expect(scrollIntoView.mock.contexts[0]).toBe(screen.getByRole("button", { name: "Settler" }));

    rerender(grid(4));

    expect(scrollIntoView).toHaveBeenCalledOnce();
  });
});
