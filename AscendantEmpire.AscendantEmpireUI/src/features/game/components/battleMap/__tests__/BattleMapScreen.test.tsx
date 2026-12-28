import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";

import { getBattleMapVision, getPlayerBattleMap } from "@/features/game/api/playerBattleMapApi";
import type { SplitSelectedForceDialogProps } from "@/features/game/components/splitForce/SplitSelectedForceDialog";
import { PLAYER_BATTLE_MAP_KEY_PREFIX } from "@/features/game/hooks/usePlayerBattleMap";
import {
  INFANTRY_TEMPLATE_ID,
  SETTLER_TEMPLATE_ID,
  mockOrganisations,
} from "@/features/game/components/splitForce/__tests__/splitFormationsFixtures";
import BattleMapScreen, { type BattleMapScreenProps } from "../BattleMapScreen";
import { playerBattleMap, SIZE, undeployedUnit } from "./battleMapFixtures";

const { getPlayerTemplates, getOrganisationTags, getOrganisationStructure } = vi.hoisted(() => ({
  getPlayerTemplates: vi.fn(),
  getOrganisationTags: vi.fn(),
  getOrganisationStructure: vi.fn(),
}));

vi.mock("@/features/unitdesign/api/templatesApi", () => ({ getPlayerTemplates }));
vi.mock("@/features/game/advisors/military/militaryApi", () => ({ getOrganisationTags, getOrganisationStructure }));
vi.mock("@/features/game/api/playerBattleMapApi", () => ({ getPlayerBattleMap: vi.fn(), getPlayerBattleMapTiles: vi.fn(), getBattleMapVision: vi.fn() }));
vi.mock("@/features/game/components/splitForce/SplitSelectedForceDialog", () => ({
  default: ({ units, battlePieces }: SplitSelectedForceDialogProps) =>
    units?.length ? (
      <div role="dialog">{battlePieces?.map(({ unitInstanceId, size, battleGroupNumber }) => `${unitInstanceId}:${size}:${battleGroupNumber}`).join(" ")}</div>
    ) : null,
}));
vi.mock("@/hooks/useBattleMapBiomes", () => ({
  useBattleMapBiomesQuery: () => ({
    data: [{ battleMapBiomeType: "Grassland", name: "Grassland", mapEditorHtmlColor: "#98c760", mapEditorIcon: null }],
    error: null,
  }),
}));

const getPlayerBattleMapMock = vi.mocked(getPlayerBattleMap);
const getBattleMapVisionMock = vi.mocked(getBattleMapVision);

const LONE_UNIT = "Settler, 1 troops";
const COMMAND_UNIT = "Settler, 2 troops";
const ROMAN_ENEMY = "Rome: Spearman, 40 troops";
const UNKNOWN_ENEMY = "An Unknown People: Spearman, 40 troops";

let queryClient: QueryClient;

const renderScreen = (overrides: Partial<BattleMapScreenProps> = {}) => {
  const props: BattleMapScreenProps = {
    gameId: 1,
    playerId: 10,
    tile: { x: 12, y: 13 },
    initialUnitId: null,
    isCheckingVision: false,
    toolbarBottomPx: 0,
    factionNameByPlayerId: new Map([[20, "Rome"]]),
    unitNameByUnitTemplateId: new Map([
      [4, "Settler"],
      [5, "Spearman"],
    ]),
    onClose: vi.fn(),
    ...overrides,
  };

  const withClient = (current: BattleMapScreenProps) => (
    <QueryClientProvider client={queryClient}>
      <BattleMapScreen {...current} />
    </QueryClientProvider>
  );

  const { rerender } = render(withClient(props));

  return { props, update: (changes: Partial<BattleMapScreenProps>) => rerender(withClient({ ...props, ...changes })) };
};

const fogCount = (state: "unexplored" | "unwatched") => document.querySelectorAll(`[data-fog="${state}"]`).length;
const tileAt = (x: number, y: number) => screen.getByTitle(new RegExp(`^\\(${x}, ${y}\\);`));

describe("BattleMapScreen", () => {
  beforeEach(() => {
    queryClient = new QueryClient();
    mockOrganisations({ getPlayerTemplates, getOrganisationTags, getOrganisationStructure });
    getPlayerBattleMapMock.mockReset().mockResolvedValue(playerBattleMap());
    getBattleMapVisionMock.mockReset().mockResolvedValue({
      size: SIZE,
      range: 10,
      tiles: Array.from({ length: SIZE * SIZE }, (_, index) => ({
        x: index % SIZE,
        y: Math.floor(index / SIZE),
        biomeTypeId: "Grassland" as const,
        battleMapBiomeTypeId: "Grassland" as const,
        altitudeLevel: 0,
        hasTree: false,
        isWatched: index < 3,
      })),
    });
  });

  it("opens with the Force's view already selected", async () => {
    renderScreen({ initialUnitId: 1 });

    expect(await screen.findByRole("button", { name: LONE_UNIT })).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByRole("button", { name: ROMAN_ENEMY })).toBeInTheDocument();
    expect(getPlayerBattleMapMock).toHaveBeenCalledWith(12, 13, expect.anything());
  });

  it("selects the Unit whose Battle button opened the map by its Unit id", async () => {
    const { units, observers } = playerBattleMap();
    // Another Unit's id on the map is the same as the Unit id asked for.
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: [{ ...units[0], id: 501 }, { ...units[1], id: 1 }], observers }));
    renderScreen({ initialUnitId: 1 });

    expect(await screen.findByRole("button", { name: LONE_UNIT })).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByRole("button", { name: COMMAND_UNIT })).toHaveAttribute("aria-pressed", "false");
  });

  it("brings the Force it was opened from into view, and leaves the scroll alone after that", async () => {
    const scrollIntoView = vi.fn();
    Element.prototype.scrollIntoView = scrollIntoView;
    renderScreen({ initialUnitId: 1 });

    expect(await screen.findByRole("button", { name: LONE_UNIT })).toBe(scrollIntoView.mock.contexts[0]);

    fireEvent.click(screen.getByRole("button", { name: COMMAND_UNIT }));
    await act(() => queryClient.invalidateQueries({ queryKey: PLAYER_BATTLE_MAP_KEY_PREFIX }));

    expect(scrollIntoView).toHaveBeenCalledOnce();
  });

  it("keeps the way back in reach below the toolbar", () => {
    renderScreen({ toolbarBottomPx: 90 });

    expect(screen.getByRole("banner")).toHaveStyle({ position: "sticky", top: "90px" });
  });

  it("opens from the tile with explored ground under haze and no enemies", async () => {
    renderScreen();

    await screen.findByRole("button", { name: LONE_UNIT });

    expect(fogCount("unexplored")).toBe(1);
    expect(fogCount("unwatched")).toBe(SIZE * SIZE - 1);
    expect(screen.queryByRole("button", { name: /Spearman/ })).not.toBeInTheDocument();
  });

  it("changes what is watched with the selection", async () => {
    renderScreen({ initialUnitId: 1 });

    fireEvent.click(await screen.findByRole("button", { name: COMMAND_UNIT }));

    expect(screen.queryByRole("button", { name: ROMAN_ENEMY })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: UNKNOWN_ENEMY })).toBeInTheDocument();
  });

  it("clears the selection on empty ground", async () => {
    renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: LONE_UNIT });

    fireEvent.click(tileAt(0, 0));

    expect(screen.queryByRole("button", { name: /Spearman/ })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: LONE_UNIT })).toHaveAttribute("aria-pressed", "false");
  });

  it("keeps the selection when an enemy is clicked", async () => {
    renderScreen({ initialUnitId: 1 });

    fireEvent.click(await screen.findByRole("button", { name: ROMAN_ENEMY }));

    expect(screen.getByRole("button", { name: ROMAN_ENEMY })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: LONE_UNIT })).toHaveAttribute("aria-pressed", "true");
  });

  it("drops the selection when the Unit has gone after a reload", async () => {
    renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: ROMAN_ENEMY });

    const { units, observers } = playerBattleMap();
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: units.slice(1), observers: observers.slice(1) }));
    await act(() => queryClient.invalidateQueries({ queryKey: PLAYER_BATTLE_MAP_KEY_PREFIX }));

    await waitFor(() => expect(screen.queryByRole("button", { name: LONE_UNIT })).not.toBeInTheDocument());
    expect(screen.queryByRole("button", { name: /Spearman/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("offers a retry and a way back when the map cannot load", async () => {
    getPlayerBattleMapMock.mockRejectedValueOnce(new Error("There is no battle map for you to view on this tile."));
    const { props } = renderScreen();

    expect(await screen.findByRole("alert")).toHaveTextContent("There is no battle map for you to view on this tile.");

    fireEvent.click(screen.getByRole("button", { name: "Campaign Map" }));
    expect(props.onClose).toHaveBeenCalledOnce();

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(await screen.findByRole("button", { name: LONE_UNIT })).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("shows heights only when asked", async () => {
    renderScreen();
    await screen.findByRole("button", { name: LONE_UNIT });

    expect(screen.queryByTestId("height-numbers")).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Heights" }));

    expect(screen.getByTestId("height-numbers").querySelectorAll("text")).toHaveLength(SIZE * SIZE - 1);
  });

  it("shows the legend only while it is switched on from the toolbar", async () => {
    renderScreen();
    await screen.findByRole("button", { name: LONE_UNIT });
    const legendButton = screen.getByRole("button", { name: "Legend" });

    expect(screen.queryByRole("complementary", { name: "Battle map legend" })).not.toBeInTheDocument();

    fireEvent.click(legendButton);
    expect(screen.getByRole("list", { name: "Biomes on this map" })).toHaveTextContent("Grassland");

    fireEvent.click(legendButton);
    expect(screen.queryByRole("complementary", { name: "Battle map legend" })).not.toBeInTheDocument();
  });

  it("checks the vision from a clicked tile", async () => {
    renderScreen({ isCheckingVision: true, initialUnitId: 1 });
    await screen.findByRole("button", { name: LONE_UNIT });

    fireEvent.change(screen.getByRole("spinbutton", { name: "Sight" }), { target: { value: "2" } });
    fireEvent.click(tileAt(4, 5));

    await waitFor(() => expect(fogCount("unexplored")).toBe(0));
    expect(getBattleMapVisionMock).toHaveBeenCalledExactlyOnceWith({ x: 12, y: 13, battleX: 4, battleY: 5, sight: 2 }, expect.anything());
    expect(fogCount("unwatched")).toBe(SIZE * SIZE - 3);
    expect(screen.queryByRole("button", { name: /Spearman/ })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: LONE_UNIT })).toBeInTheDocument();
  });

  it("checks the vision from a clicked Unit's tile", async () => {
    renderScreen({ isCheckingVision: true });

    fireEvent.click(await screen.findByRole("button", { name: LONE_UNIT }));

    await waitFor(() => expect(getBattleMapVisionMock).toHaveBeenCalledWith(expect.objectContaining({ battleX: 1, battleY: 3 }), expect.anything()));
  });

  it("asks for nothing while the Sight is not usable", async () => {
    renderScreen({ isCheckingVision: true });
    await screen.findByRole("button", { name: LONE_UNIT });

    fireEvent.change(screen.getByRole("spinbutton", { name: "Sight" }), { target: { value: "" } });
    fireEvent.click(tileAt(4, 5));

    expect(getBattleMapVisionMock).not.toHaveBeenCalled();
  });

  it("goes back to the Player's own view when the tool is turned off", async () => {
    const { update } = renderScreen({ isCheckingVision: true, initialUnitId: 1 });
    await screen.findByRole("button", { name: LONE_UNIT });
    fireEvent.click(tileAt(4, 5));
    await waitFor(() => expect(fogCount("unexplored")).toBe(0));

    update({ isCheckingVision: false });

    expect(fogCount("unexplored")).toBe(1);
    expect(screen.getByRole("button", { name: ROMAN_ENEMY })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: LONE_UNIT })).toHaveAttribute("aria-pressed", "true");
  });

  it.each([
    ["North", "before"],
    ["West", "before"],
    ["East", "after"],
    ["South", "after"],
    ["Centre", "after"],
  ] as const)("puts the %s deployment panel %s the board", async (area, side) => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: [], observers: [], undeployedUnits: [undeployedUnit(1, area)] }));
    renderScreen({ initialUnitId: 1 });

    const panel = await screen.findByRole("region", { name: `${area} deployment` });
    const position = panel.compareDocumentPosition(screen.getByTestId("gameplay-area"));

    expect(position & (side === "before" ? Node.DOCUMENT_POSITION_FOLLOWING : Node.DOCUMENT_POSITION_PRECEDING)).toBeTruthy();
    // Only the side panels share the board's row; the others are stacked above or below it.
    expect(panel.parentElement?.classList.contains("flex-col")).toBe(area !== "West" && area !== "East");
  });

  it("lists waiting Forces in one panel for each of their areas, and not on the map", async () => {
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({ units: [], observers: [], undeployedUnits: [undeployedUnit(1, "West"), undeployedUnit(2, "South"), undeployedUnit(3, "South")] }),
    );
    renderScreen({ initialUnitId: 1 });

    expect(await screen.findByRole("region", { name: "West deployment" })).toHaveTextContent("Settler1 troops");
    expect(screen.getByRole("region", { name: "South deployment" })).toHaveTextContent("Settler2 troopsSettler3 troops");
    expect(screen.getAllByRole("region", { name: / deployment$/ })).toHaveLength(2);
    expect(screen.queryByRole("button", { name: /troops$/ })).not.toBeInTheDocument();
  });

  it("lists each group of a Command as one entry, and opens the whole Command to be divided", async () => {
    const vanguard = { commandId: 9, commandName: "Vanguard" };
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({
        units: [],
        observers: [],
        undeployedUnits: [
          undeployedUnit(1, "West"),
          undeployedUnit(2, "West", vanguard),
          undeployedUnit(3, "West", { ...vanguard, battleGroupNumber: 1 }),
          undeployedUnit(4, "West", { ...vanguard, unitTemplateId: 5 }),
        ],
      }),
    );
    renderScreen();

    const entries = within(await screen.findByRole("region", { name: "West deployment" })).getAllByRole("listitem");

    expect(entries.map((entry) => entry.textContent)).toEqual(["Settler1 troops", "Vanguard2 units6 troopsSplit", "Settler3 troopsSplit"]);

    fireEvent.click(within(entries[2]).getByRole("button", { name: "Split Vanguard" }));

    expect(screen.getByRole("dialog")).toHaveTextContent("2:50:null 3:50:1 4:50:null");
  });

  it("offers Split to a lone Unit with formations, and not to a single company or an unled Unit", async () => {
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({
        undeployedUnits: [
          undeployedUnit(4, "West", { unitTemplateId: INFANTRY_TEMPLATE_ID, initialStrength: 50 }),
          undeployedUnit(5, "West", { unitTemplateId: INFANTRY_TEMPLATE_ID, initialStrength: 10 }),
          undeployedUnit(6, "West", { unitTemplateId: SETTLER_TEMPLATE_ID, initialStrength: 200 }),
          undeployedUnit(7, "West", { unitTemplateId: SETTLER_TEMPLATE_ID, initialStrength: 200, commandId: 9 }),
        ],
      }),
    );
    renderScreen({ unitNameByUnitTemplateId: new Map([[INFANTRY_TEMPLATE_ID, "Infantry"]]) });

    fireEvent.click(await screen.findByRole("button", { name: "Split Infantry" }));

    expect(screen.getAllByRole("button", { name: /^Split/ })).toHaveLength(1);
    expect(screen.getByRole("dialog")).toHaveTextContent("4:50:null");
  });

  it("lists each piece of a divided lone Unit as its own entry", async () => {
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({
        undeployedUnits: [
          undeployedUnit(501, "West", { unitInstanceId: 1, initialStrength: 30, healthyTroops: 30 }),
          undeployedUnit(502, "West", { unitInstanceId: 1, initialStrength: 20, healthyTroops: 20, battleGroupNumber: 1 }),
        ],
      }),
    );
    renderScreen();

    const entries = within(await screen.findByRole("region", { name: "West deployment" })).getAllByRole("listitem");

    expect(entries.map((entry) => entry.textContent)).toEqual(["Settler30 troopsSplit", "Settler20 troopsSplit"]);

    fireEvent.click(within(entries[1]).getByRole("button", { name: "Split Settler" }));

    expect(screen.getByRole("dialog")).toHaveTextContent("1:30:null 1:20:1");
  });

  it("shows no deployment panel once every Force is on the map", async () => {
    renderScreen();
    await screen.findByRole("button", { name: LONE_UNIT });

    expect(screen.queryByRole("region", { name: / deployment$/ })).not.toBeInTheDocument();
  });
});
