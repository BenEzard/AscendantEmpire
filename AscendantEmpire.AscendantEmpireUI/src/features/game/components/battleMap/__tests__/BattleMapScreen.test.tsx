import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";

import { deployForce, getBattleMapVision, getPlayerBattleMap, stepBattleForce, type BattleMapGroupSteps } from "@/features/game/api/playerBattleMapApi";
import type { SplitSelectedForceDialogProps } from "@/features/game/components/splitForce/SplitSelectedForceDialog";
import { PLAYER_BATTLE_MAP_KEY_PREFIX } from "@/features/game/hooks/usePlayerBattleMap";
import {
  INFANTRY_TEMPLATE_ID,
  SETTLER_TEMPLATE_ID,
  mockOrganisations,
} from "@/features/game/components/splitForce/__tests__/splitFormationsFixtures";
import BattleMapScreen, { type BattleMapScreenProps } from "../BattleMapScreen";
import { commandOf, ENEMY_OF_COMMAND, observer, ownUnit, playerBattleMap, SIZE, undeployedUnit } from "./battleMapFixtures";

const { getPlayerTemplates, getOrganisationTags, getOrganisationStructure } = vi.hoisted(() => ({
  getPlayerTemplates: vi.fn(),
  getOrganisationTags: vi.fn(),
  getOrganisationStructure: vi.fn(),
}));

vi.mock("@/features/unitdesign/api/templatesApi", () => ({ getPlayerTemplates }));
vi.mock("@/features/game/advisors/military/militaryApi", () => ({ getOrganisationTags, getOrganisationStructure }));
vi.mock("@/features/game/api/playerBattleMapApi", () => ({
  getPlayerBattleMap: vi.fn(),
  getPlayerBattleMapTiles: vi.fn(),
  getBattleMapVision: vi.fn(),
  deployForce: vi.fn(),
  stepBattleForce: vi.fn(),
}));
vi.mock("@/features/game/components/splitForce/SplitSelectedForceDialog", () => ({
  default: ({ units, battlePieces, ground, onClose, onSplitOnMap }: SplitSelectedForceDialogProps) =>
    units?.length ? (
      <div role="dialog">
        {battlePieces?.map(({ unitInstanceId, size, battleGroupNumber }) => `${unitInstanceId}:${size}:${battleGroupNumber}`).join(" ")}
        {ground && (
          <button
            type="button"
            onClick={() => {
              onSplitOnMap?.([3]);
              onClose();
            }}>
            {`Units ${units.map((unit) => unit.id).join(", ")} at ${ground.origin.x}, ${ground.origin.y}`}
          </button>
        )}
      </div>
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
const deployForceMock = vi.mocked(deployForce);
const stepBattleForceMock = vi.mocked(stepBattleForce);

const COMMAND_OF_ONE = "Settler, 1 troops";
const COMMAND_UNIT = "Settler, 2 troops";
const ROMAN_ENEMY = "Rome: Spearman, 40 troops";
const UNKNOWN_ENEMY = "An Unknown People: Spearman, 40 troops";

const STEPS_OF_COMMAND_OF_ONE: BattleMapGroupSteps[] = [
  {
    battleUnitIds: [1],
    steps: [
      { x: 1, y: 2, cost: 1.5, isBlocked: false, isClosedByTerrain: false, refusals: [], entryRefusals: [] },
      { x: 0, y: 3, cost: null, isBlocked: false, isClosedByTerrain: false, refusals: ["Settler #1: Too little movement."], entryRefusals: [] },
      { x: 2, y: 2, cost: null, isBlocked: true, isClosedByTerrain: false, refusals: ["Another force is already on that tile."], entryRefusals: [] },
      { x: 0, y: 2, cost: null, isBlocked: true, isClosedByTerrain: true, refusals: ["Settler #1: Cannot enter the sea."], entryRefusals: [] },
    ],
    actions: [],
  },
];

/** Units 2 and 3 of the Command together on (4, 3), offered a split. */
const splittableCommand = (disabledReasons: string[] = []) =>
  playerBattleMap({
    units: [ownUnit(1, commandOf(1), 1), ownUnit(2, 9, 4), ownUnit(3, 9, 4)],
    groupSteps: [
      {
        battleUnitIds: [2, 3],
        steps: [],
        actions: [{ actionType: "SplitForce", label: "Split Force", displayOrder: 1000, isEnabled: disabledReasons.length === 0, disabledReasons }],
      },
    ],
  });

let queryClient: QueryClient;

const renderScreen = (overrides: Partial<BattleMapScreenProps> = {}) => {
  const props: BattleMapScreenProps = {
    gameId: 1,
    playerId: 10,
    tile: { x: 12, y: 13 },
    initialUnitId: null,
    isCheckingVision: false,
    isCovered: false,
    openToast: vi.fn(),
    toolbarBottomPx: 0,
    ruler: "Queen Boudica",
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

const dataTransfer = { setData: vi.fn() };

/** Drops what is being dragged as a browser would, only where the drag is allowed. */
const dropOn = (target: Element) => {
  if (!fireEvent.dragOver(target, { dataTransfer })) {
    fireEvent.drop(target, { dataTransfer });
  }
};

/** Holds a tile for longer than a hold needs, then lets go. */
const holdTile = async (x: number, y: number) => {
  fireEvent.pointerDown(tileAt(x, y), { button: 0 });
  await act(() => new Promise((resolve) => setTimeout(resolve, 400)));
  fireEvent.pointerUp(tileAt(x, y));
  fireEvent.click(tileAt(x, y));
};

describe("BattleMapScreen", () => {
  beforeEach(() => {
    stepBattleForceMock.mockReset().mockResolvedValue();
    queryClient = new QueryClient();
    mockOrganisations({ getPlayerTemplates, getOrganisationTags, getOrganisationStructure });
    deployForceMock.mockReset().mockResolvedValue();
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

    expect(await screen.findByRole("button", { name: COMMAND_OF_ONE })).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByRole("button", { name: ROMAN_ENEMY })).toBeInTheDocument();
    expect(getPlayerBattleMapMock).toHaveBeenCalledWith(12, 13, expect.anything());
  });

  it("selects the Unit whose Battle button opened the map by its Unit id", async () => {
    const { units, observers } = playerBattleMap();
    // Another Unit's id on the map is the same as the Unit id asked for.
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: [{ ...units[0], id: 501 }, { ...units[1], id: 1 }], observers }));
    renderScreen({ initialUnitId: 1 });

    expect(await screen.findByRole("button", { name: COMMAND_OF_ONE })).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByRole("button", { name: COMMAND_UNIT })).toHaveAttribute("aria-pressed", "false");
  });

  it("brings the Force it was opened from into view, and leaves the scroll alone after that", async () => {
    const scrollIntoView = vi.fn();
    Element.prototype.scrollIntoView = scrollIntoView;
    renderScreen({ initialUnitId: 1 });

    expect(await screen.findByRole("button", { name: COMMAND_OF_ONE })).toBe(scrollIntoView.mock.contexts[0]);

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

    await screen.findByRole("button", { name: COMMAND_OF_ONE });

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
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    fireEvent.click(tileAt(0, 0));

    expect(screen.queryByRole("group", { name: "Selected force" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Spearman/ })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: COMMAND_OF_ONE })).toHaveAttribute("aria-pressed", "false");
  });

  it("keeps the selection when an enemy is clicked", async () => {
    renderScreen({ initialUnitId: 1 });

    fireEvent.click(await screen.findByRole("button", { name: ROMAN_ENEMY }));

    expect(screen.getByRole("button", { name: ROMAN_ENEMY })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: COMMAND_OF_ONE })).toHaveAttribute("aria-pressed", "true");
  });

  it("shows the selected Force with its movement, and borders only the tiles closed by their terrain", async () => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ groupSteps: STEPS_OF_COMMAND_OF_ONE }));
    renderScreen({ initialUnitId: 1 });

    const toolbar = await screen.findByRole("group", { name: "Selected force" });

    expect(within(toolbar).getByRole("button", { name: "Settler: 1 healthy, 0 injured, 4.5 / 6 movement points" })).toBeInTheDocument();
    expect(screen.getAllByTestId(/^blocked-tile-/).map((tile) => tile.dataset.testid)).toEqual(["blocked-tile-0-2"]);
  });

  it.each([
    ["a Command of one Unit", COMMAND_OF_ONE],
    ["a Command of several", COMMAND_UNIT],
  ])("brings %s back into view from its toolbar, and keeps it selected", async (_, unitName) => {
    renderScreen();
    fireEvent.click(await screen.findByRole("button", { name: unitName }));
    const scrollIntoView = vi.fn();
    Element.prototype.scrollIntoView = scrollIntoView;

    fireEvent.click(within(screen.getByRole("group", { name: "Selected force" })).getByRole("button"));

    const unit = screen.getByRole("button", { name: unitName });
    expect(scrollIntoView.mock.contexts).toEqual([unit]);
    expect(unit).toHaveAttribute("aria-pressed", "true");
  });

  it("moves a Force to the selected section of the Forces tab as it is selected", async () => {
    renderScreen();
    const lone = await screen.findByRole("button", { name: COMMAND_OF_ONE });
    fireEvent.click(screen.getByRole("button", { name: "Forces" }));

    expect(screen.queryByRole("region", { name: "Selected Force" })).not.toBeInTheDocument();
    fireEvent.click(lone);

    expect(within(screen.getByRole("region", { name: "Selected Force" })).getAllByRole("button")).toHaveLength(1);
    expect(within(screen.getByRole("region", { name: "Other deployed Forces" })).getAllByRole("button")).toHaveLength(2);
  });

  it.each([1, 2, 3])("brings Unit %i into view from its card in the Forces tab, and leaves the selection alone", async (unitId) => {
    renderScreen({ initialUnitId: 1 });
    const unit = await screen.findByRole("button", { name: `Settler, ${unitId} troops` });
    fireEvent.click(screen.getByRole("button", { name: "Forces" }));
    const scrollIntoView = vi.fn();
    Element.prototype.scrollIntoView = scrollIntoView;

    const cards = screen.getAllByRole("region", { name: /Force/ }).flatMap((section) => within(section).getAllByRole("button"));
    fireEvent.click(cards.find((card) => card.getAttribute("aria-label")?.startsWith(`Settler: ${unitId} healthy`))!);

    expect(scrollIntoView.mock.contexts).toEqual([unit]);
    expect(screen.getByRole("button", { name: COMMAND_OF_ONE })).toHaveAttribute("aria-pressed", "true");
  });

  it.each([
    ["what a step costs", 1, 2, "Grassland(1, 2)Height 0Costs 1.5 MP"],
    ["why a step cannot be afforded", 0, 3, "Grassland(0, 3)Height 0Settler #1: Too little movement."],
  ])("says %s when a tile beside the Force is clicked, and keeps the selection", async (_, x, y, text) => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ groupSteps: STEPS_OF_COMMAND_OF_ONE }));
    renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    fireEvent.click(tileAt(x, y));

    expect(screen.getByRole("group", { name: "Selected tile" })).toHaveTextContent(text);
    expect(screen.getByRole("button", { name: COMMAND_OF_ONE })).toHaveAttribute("aria-pressed", "true");
  });

  it("gives the reason for a tile an enemy stands on", async () => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ groupSteps: STEPS_OF_COMMAND_OF_ONE }));
    renderScreen({ initialUnitId: 1 });

    fireEvent.click(await screen.findByRole("button", { name: ROMAN_ENEMY }));

    expect(screen.getByRole("group", { name: "Selected tile" })).toHaveTextContent("Another force is already on that tile.");
  });

  it("says only that an unexplored tile is unexplored", async () => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: [{ ...ownUnit(1, commandOf(1), SIZE - 2), y: SIZE - 1 }] }));
    renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    fireEvent.click(tileAt(SIZE - 1, SIZE - 1));

    expect(screen.getByRole("group", { name: "Selected tile" }).textContent).toBe("Unexplored");
  });

  it("shows the tile the selected Force stands on, until one beside it is clicked", async () => {
    renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });
    const selectedTile = () => screen.getByRole("group", { name: "Selected tile" });

    expect(selectedTile().textContent).toBe("Grassland(1, 3)Height 0");
    fireEvent.click(tileAt(1, 2));
    expect(selectedTile()).toHaveTextContent("(1, 2)");
    fireEvent.click(screen.getByRole("button", { name: COMMAND_OF_ONE }));
    expect(selectedTile()).toHaveTextContent("(1, 3)");
  });

  it("goes back to the Force's own tile when it moves or another is selected", async () => {
    renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });
    const selectedTile = () => screen.getByRole("group", { name: "Selected tile" });

    fireEvent.click(tileAt(1, 2));
    fireEvent.click(screen.getByRole("button", { name: COMMAND_UNIT }));
    expect(selectedTile()).toHaveTextContent("(4, 3)");

    fireEvent.click(screen.getByRole("button", { name: COMMAND_OF_ONE }));
    fireEvent.click(tileAt(1, 2));
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: [ownUnit(1, commandOf(1), 2)] }));
    fireEvent.keyDown(window, { code: "Numpad6" });

    await waitFor(() => expect(selectedTile()).toHaveTextContent("(2, 3)"));
  });

  it("drops the selection when the Unit has gone after a reload", async () => {
    renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: ROMAN_ENEMY });

    const { units, observers } = playerBattleMap();
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: units.slice(1), observers: observers.slice(1) }));
    await act(() => queryClient.invalidateQueries({ queryKey: PLAYER_BATTLE_MAP_KEY_PREFIX }));

    await waitFor(() => expect(screen.queryByRole("button", { name: COMMAND_OF_ONE })).not.toBeInTheDocument());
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
    expect(await screen.findByRole("button", { name: COMMAND_OF_ONE })).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("shows heights only when asked from the Legend tab, and keeps them when the tab changes", async () => {
    renderScreen();
    await screen.findByRole("button", { name: COMMAND_OF_ONE });
    fireEvent.click(screen.getByRole("button", { name: "Forces" }));

    expect(screen.queryByRole("switch")).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("tab", { name: "Legend" }));
    expect(screen.queryByTestId("height-numbers")).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("switch", { name: "Show heights" }));
    fireEvent.click(screen.getByRole("tab", { name: "Forces" }));

    expect(screen.getByTestId("height-numbers").querySelectorAll("text")).toHaveLength(SIZE * SIZE - 1);

    fireEvent.click(screen.getByRole("tab", { name: "Legend" }));
    expect(screen.getByRole("switch")).toBeChecked();
    fireEvent.click(screen.getByRole("switch"));

    expect(screen.queryByTestId("height-numbers")).not.toBeInTheDocument();
  });

  it.each([
    ["none", {}],
    ["some", { undeployedUnits: [undeployedUnit(4, "West")] }],
  ])("keeps the legend in the side panel's last tab with %s waiting to deploy", async (_, overrides) => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap(overrides));
    renderScreen();
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    const lastTab = screen.getAllByRole("tab", { hidden: true }).at(-1)!;
    fireEvent.click(lastTab);

    expect(lastTab).toHaveTextContent("Legend");
    expect(screen.getByRole("list", { name: "Biomes on this map", hidden: true })).toHaveTextContent("Grassland");
    expect(screen.queryByRole("button", { name: "Legend" })).not.toBeInTheDocument();
  });

  it("checks the vision from a clicked tile", async () => {
    renderScreen({ isCheckingVision: true, initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    fireEvent.change(screen.getByRole("spinbutton", { name: "Sight" }), { target: { value: "2" } });
    fireEvent.click(tileAt(4, 5));

    await waitFor(() => expect(fogCount("unexplored")).toBe(0));
    expect(getBattleMapVisionMock).toHaveBeenCalledExactlyOnceWith({ x: 12, y: 13, battleX: 4, battleY: 5, sight: 2 }, expect.anything());
    expect(fogCount("unwatched")).toBe(SIZE * SIZE - 3);
    expect(screen.queryByRole("button", { name: /Spearman/ })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: COMMAND_OF_ONE })).toBeInTheDocument();
  });

  it("checks the vision from a clicked Unit's tile", async () => {
    renderScreen({ isCheckingVision: true });

    fireEvent.click(await screen.findByRole("button", { name: COMMAND_OF_ONE }));

    await waitFor(() => expect(getBattleMapVisionMock).toHaveBeenCalledWith(expect.objectContaining({ battleX: 1, battleY: 3 }), expect.anything()));
  });

  it("asks for nothing while the Sight is not usable", async () => {
    renderScreen({ isCheckingVision: true });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    fireEvent.change(screen.getByRole("spinbutton", { name: "Sight" }), { target: { value: "" } });
    fireEvent.click(tileAt(4, 5));

    expect(getBattleMapVisionMock).not.toHaveBeenCalled();
  });

  it("goes back to the Player's own view when the tool is turned off", async () => {
    const { update } = renderScreen({ isCheckingVision: true, initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });
    fireEvent.click(tileAt(4, 5));
    await waitFor(() => expect(fogCount("unexplored")).toBe(0));

    update({ isCheckingVision: false });

    expect(fogCount("unexplored")).toBe(1);
    expect(screen.getByRole("button", { name: ROMAN_ENEMY })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: COMMAND_OF_ONE })).toHaveAttribute("aria-pressed", "true");
  });

  it("lists waiting Forces in one section for each of their areas, and not on the map", async () => {
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({ units: [], observers: [], undeployedUnits: [undeployedUnit(1, "West"), undeployedUnit(2, "South"), undeployedUnit(3, "South")] }),
    );
    renderScreen({ initialUnitId: 1 });

    expect(await screen.findByRole("region", { name: "West deployment" })).toHaveTextContent("West: 1 to deploy.Settler (1/0)");
    expect(screen.getByRole("region", { name: "South deployment" })).toHaveTextContent("South: 2 to deploy.Settler (2/0)Settler (3/0)");
    expect(screen.getAllByRole("region", { name: / deployment$/ })).toHaveLength(2);
    expect(screen.queryByRole("button", { name: /troops$/ })).not.toBeInTheDocument();
  });

  it("lists each group of a Command as one entry, with one Split for the whole Command", async () => {
    const vanguard = { commandId: 9, forceName: "Vanguard" };
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({
        units: [],
        observers: [],
        undeployedUnits: [
          undeployedUnit(1, "West"),
          undeployedUnit(2, "West", { ...vanguard, injuredTroops: 1 }),
          undeployedUnit(3, "West", { ...vanguard, battleGroupNumber: 1 }),
          undeployedUnit(4, "West", { ...vanguard, unitTemplateId: 5, injuredTroops: 7 }),
        ],
      }),
    );
    renderScreen();

    const command = within(await screen.findByRole("group", { name: "Vanguard" }));

    expect(command.getAllByRole("listitem").map((entry) => entry.textContent)).toEqual(["Vanguard (6/8)", "Settler (3/0)"]);

    fireEvent.click(command.getByRole("button", { name: "Split Vanguard" }));

    expect(screen.getByRole("dialog")).toHaveTextContent("2:50:null 3:50:1 4:50:null");
  });

  it("offers Split to a Command of one Unit with formations, and not to one with nothing to cut or regroup", async () => {
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({
        undeployedUnits: [
          undeployedUnit(4, "West", { forceName: "Infantry Command", unitTemplateId: INFANTRY_TEMPLATE_ID, initialStrength: 50 }),
          undeployedUnit(5, "West", { unitTemplateId: INFANTRY_TEMPLATE_ID, initialStrength: 10 }),
          undeployedUnit(6, "West", { unitTemplateId: SETTLER_TEMPLATE_ID, initialStrength: 200 }),
          undeployedUnit(7, "West", { unitTemplateId: SETTLER_TEMPLATE_ID, initialStrength: 200, commandId: 9 }),
          // Of another type, so it can never join the Settlers above.
          undeployedUnit(8, "West", { unitTemplateId: INFANTRY_TEMPLATE_ID, initialStrength: 10, commandId: 9, battleGroupNumber: 1 }),
        ],
      }),
    );
    renderScreen({ unitNameByUnitTemplateId: new Map([[INFANTRY_TEMPLATE_ID, "Infantry"]]) });

    fireEvent.click(await screen.findByRole("button", { name: "Split Infantry Command" }));

    expect(screen.getAllByRole("button", { name: /^Split/ })).toHaveLength(1);
    expect(screen.getByRole("dialog")).toHaveTextContent("4:50:null");
  });

  it("lists each piece of a divided Unit as its own entry", async () => {
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({
        undeployedUnits: [
          undeployedUnit(501, "West", { unitInstanceId: 1, initialStrength: 30, healthyTroops: 30 }),
          undeployedUnit(502, "West", { unitInstanceId: 1, initialStrength: 20, healthyTroops: 20, battleGroupNumber: 1 }),
        ],
      }),
    );
    renderScreen();

    const force = within(await screen.findByRole("group", { name: "Settler" }));

    expect(force.getAllByRole("listitem").map((entry) => entry.textContent)).toEqual(["Settler (30/0)", "Settler (20/0)"]);

    fireEvent.click(force.getByRole("button", { name: "Split Settler" }));

    expect(screen.getByRole("dialog")).toHaveTextContent("1:30:null 1:20:1");
  });

  it("counts the entries still to deploy in each panel", async () => {
    const vanguard = { commandId: 9, forceName: "Vanguard" };
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({
        undeployedUnits: [
          undeployedUnit(501, "West", vanguard),
          undeployedUnit(502, "West", vanguard),
          undeployedUnit(503, "West", { ...vanguard, battleGroupNumber: 1 }),
          undeployedUnit(504, "West"),
          undeployedUnit(505, "South"),
        ],
      }),
    );
    renderScreen();

    expect(await screen.findByRole("region", { name: "West deployment" })).toHaveTextContent("3 to deploy.");
    expect(screen.getByRole("region", { name: "South deployment" })).toHaveTextContent("1 to deploy.");
  });

  it("marks the deployment area while a Force is dragged", async () => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ undeployedUnits: [undeployedUnit(501, "West")] }));
    renderScreen();
    const entry = await screen.findByRole("listitem");

    expect(screen.queryByTestId("deployment-area")).not.toBeInTheDocument();

    fireEvent.dragStart(entry, { dataTransfer });
    expect([...screen.getByTestId("deployment-area").children].map((tile) => tile.getAttribute("data-testid"))).toEqual(
      [2, 3, 4, 5].map((y) => `deployment-tile-2-${y}`),
    );

    fireEvent.dragEnd(entry, { dataTransfer });
    expect(screen.queryByTestId("deployment-area")).not.toBeInTheDocument();
    expect(deployForceMock).not.toHaveBeenCalled();
  });

  it.each([
    ["North", 2],
    ["South", 5],
    ["Centre", 2],
  ] as const)("scrolls to the first row of the %s area each time a waiting Force is clicked", async (area, row) => {
    const scrollIntoView = vi.fn();
    Element.prototype.scrollIntoView = scrollIntoView;
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ undeployedUnits: [undeployedUnit(501, area)] }));
    renderScreen();
    const entry = await screen.findByRole("listitem");

    expect(scrollIntoView).not.toHaveBeenCalled();

    fireEvent.click(entry);
    expect(scrollIntoView).toHaveBeenCalledOnce();
    expect(scrollIntoView.mock.contexts[0]).toHaveStyle({ top: `${row * 50}px`, height: "50px" });

    fireEvent.click(entry);
    expect(scrollIntoView).toHaveBeenCalledTimes(2);
  });

  it.each([
    ["West", 2],
    ["East", 5],
  ] as const)("scrolls the board sideways, and not the page, to the %s column", async (area, column) => {
    const scrollIntoView = vi.fn();
    const scrollTo = vi.fn();
    Element.prototype.scrollIntoView = scrollIntoView;
    Element.prototype.scrollTo = scrollTo;
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ undeployedUnits: [undeployedUnit(501, area)] }));
    renderScreen();

    fireEvent.click(await screen.findByRole("listitem"));

    // The middle of the column, as jsdom gives the board no width.
    expect(scrollTo).toHaveBeenCalledExactlyOnceWith({ left: (column + 0.5) * 50, behavior: "smooth" });
    expect(scrollIntoView).not.toHaveBeenCalled();
  });

  it.each(["North", "East", "South", "West", "Centre"] as const)("keeps the %s area marked once its entry is clicked, taking drops only during a drag, until the map is clicked", async (area) => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ undeployedUnits: [undeployedUnit(501, area)] }));
    renderScreen();
    const entry = await screen.findByRole("listitem");

    fireEvent.click(entry);
    expect(screen.getByTestId("deployment-area")).toHaveClass("pointer-events-none");

    fireEvent.dragStart(entry, { dataTransfer });
    expect(screen.getByTestId("deployment-area")).not.toHaveClass("pointer-events-none");

    fireEvent.dragEnd(entry, { dataTransfer });
    expect(screen.getByTestId("deployment-area")).toHaveClass("pointer-events-none");

    fireEvent.click(tileAt(4, 4));
    expect(screen.queryByTestId("deployment-area")).not.toBeInTheDocument();
  });

  it.each([
    ["West", "West"],
    ["West", "South"],
    ["South", "West"],
    ["South", "South"],
  ] as const)("marks the dragged Force's area over the one clicked, which stays marked unless that is where it deploys: %s clicked, %s dragged", async (clicked, dragged) => {
    const firstTile = { West: "deployment-tile-2-2", South: "deployment-tile-2-5" };
    const markedTile = () => screen.queryByTestId("deployment-area")?.firstElementChild?.getAttribute("data-testid");
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: [], observers: [], undeployedUnits: [undeployedUnit(501, "West"), undeployedUnit(502, "South")] }));
    renderScreen();
    const entryIn = (area: string) => within(screen.getByRole("region", { name: `${area} deployment` })).getByRole("listitem");
    await screen.findByRole("region", { name: "West deployment" });

    fireEvent.click(entryIn(clicked));
    expect(markedTile()).toBe(firstTile[clicked]);

    fireEvent.dragStart(entryIn(dragged), { dataTransfer });
    expect(markedTile()).toBe(firstTile[dragged]);

    dropOn(screen.getByTestId(firstTile[dragged]));
    await waitFor(() => expect(getPlayerBattleMapMock).toHaveBeenCalledTimes(2));
    await waitFor(() => expect(markedTile()).toBe(clicked === dragged ? undefined : firstTile[clicked]));
    expect(document.querySelector('[data-drop-target="true"]')).toBeNull();
  });

  it("marks the tile a drop would land on, and none once the drag leaves the area", async () => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ undeployedUnits: [undeployedUnit(501, "West")] }));
    renderScreen();
    fireEvent.dragStart(await screen.findByRole("listitem"), { dataTransfer });

    const [first, second] = [3, 4].map((y) => screen.getByTestId(`deployment-tile-2-${y}`));
    const targets = () => [...document.querySelectorAll('[data-drop-target="true"]')];

    expect(targets()).toEqual([]);

    fireEvent.dragOver(first, { dataTransfer });
    expect(targets()).toEqual([first]);

    fireEvent.dragOver(second, { dataTransfer });
    fireEvent.dragLeave(first, { dataTransfer });
    expect(targets()).toEqual([second]);

    fireEvent.dragLeave(second, { dataTransfer });
    expect(targets()).toEqual([]);
  });

  it("deploys the whole entry where it is dropped, then selects it on the map", async () => {
    const vanguard = { commandId: 9, forceName: "Vanguard" };
    const waiting = [
      undeployedUnit(501, "West", vanguard),
      undeployedUnit(502, "West", vanguard),
      undeployedUnit(503, "West", { ...vanguard, battleGroupNumber: 1 }),
    ];
    getPlayerBattleMapMock.mockResolvedValueOnce(playerBattleMap({ units: [], observers: [], undeployedUnits: waiting }));
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({
        units: [ownUnit(501, 9, 2), ownUnit(502, 9, 2)],
        observers: [observer(9, 2, [ENEMY_OF_COMMAND])],
        undeployedUnits: waiting.slice(2),
      }),
    );
    renderScreen();

    fireEvent.dragStart((await screen.findAllByRole("listitem"))[0], { dataTransfer });
    dropOn(screen.getByTestId("deployment-tile-2-3"));

    expect(screen.queryByTestId("deployment-area")).not.toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole("button", { name: "Settler, 502 troops; Settler, 501 troops" })).toHaveAttribute("aria-pressed", "true"));
    expect(deployForceMock).toHaveBeenCalledExactlyOnceWith({ battleUnitIds: [501, 502], x: 2, y: 3 });
    expect(screen.getByRole("button", { name: UNKNOWN_ENEMY })).toBeInTheDocument();
    expect(screen.getAllByRole("listitem").map((entry) => entry.textContent)).toEqual(["Settler (503/0)"]);
  });

  it("takes no drop on another Force or outside the area", async () => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: [ownUnit(1, commandOf(1), 2)], undeployedUnits: [undeployedUnit(501, "West")] }));
    renderScreen();

    fireEvent.dragStart(await screen.findByRole("listitem"), { dataTransfer });
    dropOn(screen.getByRole("button", { name: COMMAND_OF_ONE }));
    dropOn(tileAt(4, 4));

    expect(deployForceMock).not.toHaveBeenCalled();
  });

  it("keeps a refused Force in the panel and says why", async () => {
    deployForceMock.mockRejectedValue(new Error("You can only deploy during your own battle turn."));
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ undeployedUnits: [undeployedUnit(501, "West")] }));
    renderScreen();

    fireEvent.dragStart(await screen.findByRole("listitem"), { dataTransfer });
    dropOn(screen.getByTestId("deployment-tile-2-4"));

    expect(await screen.findByRole("alert")).toHaveTextContent("You can only deploy during your own battle turn.");
    expect(screen.getByRole("listitem")).toHaveTextContent("Settler (501/0)");
  });

  it("steps the selected Force with the numpad, then shows what it sees from there", async () => {
    getPlayerBattleMapMock.mockResolvedValueOnce(playerBattleMap());
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: [ownUnit(1, commandOf(1), 2)], observers: [observer(commandOf(1), 2, [ENEMY_OF_COMMAND])] }));
    renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    fireEvent.keyDown(window, { code: "Numpad6" });

    expect(await screen.findByRole("button", { name: UNKNOWN_ENEMY })).toBeInTheDocument();
    expect(stepBattleForceMock).toHaveBeenCalledExactlyOnceWith({ battleUnitId: 1, direction: "East" });
    expect(screen.queryByRole("button", { name: ROMAN_ENEMY })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: COMMAND_OF_ONE })).toHaveAttribute("aria-pressed", "true");
  });

  it("takes no second step until the map shows the first", async () => {
    let finishStep = () => {};
    stepBattleForceMock.mockImplementation(() => new Promise<void>((resolve) => (finishStep = resolve)));
    renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    fireEvent.keyDown(window, { code: "Numpad6" });
    await waitFor(() => expect(stepBattleForceMock).toHaveBeenCalledOnce());
    fireEvent.keyDown(window, { code: "Numpad6" });
    await act(async () => finishStep());

    expect(stepBattleForceMock).toHaveBeenCalledOnce();
  });

  it("steps onto a neighbouring tile that is held, and keeps the selection", async () => {
    renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    await holdTile(0, 4);

    expect(stepBattleForceMock).toHaveBeenCalledExactlyOnceWith({ battleUnitId: 1, direction: "SouthWest" });
    expect(screen.getByRole("button", { name: COMMAND_OF_ONE })).toHaveAttribute("aria-pressed", "true");
  });

  it("says when a held tile is too far away", async () => {
    const { props } = renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    await holdTile(1, 6);

    expect(stepBattleForceMock).not.toHaveBeenCalled();
    expect(props.openToast).toHaveBeenCalledExactlyOnceWith("Forces can only be moved to a neighbouring tile for now.", "warning");
  });

  it("says why a step was refused", async () => {
    stepBattleForceMock.mockRejectedValue(new Error("Another force is already on that tile."));
    const { props } = renderScreen({ initialUnitId: 1 });
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    fireEvent.keyDown(window, { code: "Numpad6" });

    await waitFor(() => expect(props.openToast).toHaveBeenCalledExactlyOnceWith("Another force is already on that tile.", "danger"));
  });

  it.each<[string, Partial<BattleMapScreenProps>]>([
    ["nothing is selected", {}],
    ["the vision tool is on", { initialUnitId: 1, isCheckingVision: true }],
    ["something covers the map", { initialUnitId: 1, isCovered: true }],
  ])("moves nothing with the numpad while %s", async (_, props) => {
    renderScreen(props);
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    fireEvent.keyDown(window, { code: "Numpad6" });
    await act(async () => {});

    expect(stepBattleForceMock).not.toHaveBeenCalled();
  });

  it("offers the selected Force's actions, but not while checking vision", async () => {
    getPlayerBattleMapMock.mockResolvedValue(splittableCommand());
    const { update } = renderScreen({ initialUnitId: 2 });

    expect(await screen.findByRole("button", { name: "Split Force" })).toBeEnabled();

    update({ isCheckingVision: true });
    expect(screen.queryByLabelText("Context action toolbar")).not.toBeInTheDocument();

    update({ isCheckingVision: false });
    fireEvent.click(screen.getByRole("button", { name: COMMAND_OF_ONE }));
    expect(screen.queryByLabelText("Context action toolbar")).not.toBeInTheDocument();
  });

  it("says why an action cannot be taken", async () => {
    getPlayerBattleMapMock.mockResolvedValue(splittableCommand(["You can only split a force during your own battle turn."]));
    renderScreen({ initialUnitId: 2 });

    expect(await screen.findByRole("button", { name: /^Split Force . You can only split a force during your own battle turn\.$/ })).toBeDisabled();
  });

  it("splits the selected group, and keeps the part that stayed selected", async () => {
    getPlayerBattleMapMock.mockResolvedValue(splittableCommand());
    renderScreen({ initialUnitId: 2 });
    fireEvent.click(await screen.findByRole("button", { name: "Split Force" }));

    // The map is fetched again before the dialog is told that the split happened.
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ units: [{ ...ownUnit(2, 9, 5), battleGroupNumber: 1 }, ownUnit(3, 9, 4)] }));
    await act(() => queryClient.invalidateQueries({ queryKey: PLAYER_BATTLE_MAP_KEY_PREFIX }));
    fireEvent.click(await screen.findByRole("button", { name: "Units 2, 3 at 5, 3" }));

    const selected = within(screen.getByRole("group", { name: "Selected force" })).getAllByRole("button");
    expect(selected.map((unit) => unit.getAttribute("aria-label"))).toEqual(["Settler: 3 healthy, 0 injured"]);
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("shows no deployment panel once every Force is on the map", async () => {
    renderScreen();
    await screen.findByRole("button", { name: COMMAND_OF_ONE });

    expect(screen.queryByRole("region", { name: / deployment$/ })).not.toBeInTheDocument();
  });
});
