import { QueryClient, QueryClientProvider, focusManager } from "@tanstack/react-query";
import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";

import { ApiError } from "@/api/http";
import { getPlayerBattleMap } from "@/features/game/api/playerBattleMapApi";
import { getCurrentBattleTurn, postEndBattleTurn, type CurrentBattleTurn, type PossibleAction } from "@/features/game/api/turnApi";
import { campaignPossibleActionsKey } from "@/features/game/hooks/useCampaignPossibleActions";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import BattleMapScreen from "../BattleMapScreen";
import { playerBattleMap, undeployedUnit } from "./battleMapFixtures";

vi.mock("@/features/unitdesign/api/templatesApi", () => ({ getPlayerTemplates: vi.fn().mockResolvedValue([]) }));
vi.mock("@/features/game/advisors/military/militaryApi", () => ({
  getOrganisationTags: vi.fn().mockResolvedValue([]),
  getOrganisationStructure: vi.fn().mockResolvedValue([]),
}));
vi.mock("@/features/game/api/playerBattleMapApi", () => ({ getPlayerBattleMap: vi.fn() }));
vi.mock("@/features/game/api/turnApi", () => ({ getCurrentBattleTurn: vi.fn(), postEndBattleTurn: vi.fn() }));
vi.mock("@/features/game/components/splitForce/SplitSelectedForceDialog", () => ({ default: () => null }));
vi.mock("@/hooks/useBattleMapBiomes", () => ({ useBattleMapBiomesQuery: () => ({ data: [], error: null }) }));

const getPlayerBattleMapMock = vi.mocked(getPlayerBattleMap);
const getCurrentBattleTurnMock = vi.mocked(getCurrentBattleTurn);
const postEndBattleTurnMock = vi.mocked(postEndBattleTurn);

const BATTLE_ID = 42;
const OWN_TURN: CurrentBattleTurn = { playerId: 10, factionName: "Iceni", roundNumber: 3, isYourTurn: true };
const ROMAN_TURN: CurrentBattleTurn = { playerId: 20, factionName: "Rome", roundNumber: 3, isYourTurn: false };
const MOVABLE_UNIT = { id: 1, type: "ForceNeedsOrders" } as PossibleAction;

const openToast = vi.fn();
let queryClient: QueryClient;

const renderScreen = () =>
  render(
    <QueryClientProvider client={queryClient}>
      <BattleMapScreen
        gameId={1}
        playerId={10}
        tile={{ x: 12, y: 13 }}
        initialUnitId={null}
        isCheckingVision={false}
        isCovered={false}
        openToast={openToast}
        toolbarBottomPx={0}
        ruler="Queen Boudica"
        factionNameByPlayerId={new Map()}
        onClose={vi.fn()}
      />
    </QueryClientProvider>,
  );

const findEndButton = () => screen.findByRole("button", { name: "End Battle Turn" });

const pressEndTurn = async () => {
  await waitFor(async () => expect(await findEndButton()).toBeEnabled());
  fireEvent.click(await findEndButton());
};

const refocusWindow = () =>
  act(async () => {
    focusManager.setFocused(false);
    focusManager.setFocused(true);
  });

describe("BattleMapScreen battle turn", () => {
  beforeEach(() => {
    // As the app sets it, so only a query that asks for it is read again on focus.
    queryClient = new QueryClient({ defaultOptions: { queries: { refetchOnWindowFocus: false } } });
    openToast.mockReset();
    getPlayerBattleMapMock.mockReset().mockResolvedValue(playerBattleMap({ battleId: BATTLE_ID }));
    getCurrentBattleTurnMock.mockReset().mockResolvedValue(OWN_TURN);
    postEndBattleTurnMock.mockReset().mockResolvedValue({ turnEnded: true, possibleActions: [] });
  });

  afterEach(() => focusManager.setFocused(undefined));

  it("shows the round and lets the player end their own turn", async () => {
    renderScreen();

    expect(await findEndButton()).toBeEnabled();
    expect(screen.getByText("Round 3: your battle turn")).toBeInTheDocument();
    expect(getCurrentBattleTurnMock).toHaveBeenCalledWith(BATTLE_ID);
  });

  it("names whoever is taking the turn, and does not let the player end it", async () => {
    getCurrentBattleTurnMock.mockResolvedValue(ROMAN_TURN);
    renderScreen();

    expect(await findEndButton()).toBeDisabled();
    expect(screen.getByText("Round 3: Rome's battle turn")).toBeInTheDocument();
  });

  it("notifies the player of what is left to do in the battle only during their own turn, and selects the Unit clicked", async () => {
    getPlayerBattleMapMock.mockResolvedValue(
      playerBattleMap({ battleId: BATTLE_ID, groupSteps: [{ battleUnitIds: [1], steps: [{ x: 1, y: 2, cost: 1, isBlocked: false, isClosedByTerrain: false, refusals: [], entryRefusals: [] }], actions: [] }] }),
    );
    renderScreen();

    fireEvent.click(await screen.findByRole("button", { name: "Notifications (1)" }));
    fireEvent.click(screen.getByRole("button", { name: /Settler \(4\.5\/6\)$/ }));
    expect(screen.getByRole("button", { name: "Unit, 1 troops" })).toHaveAttribute("aria-pressed", "true");

    getCurrentBattleTurnMock.mockResolvedValue(ROMAN_TURN);
    await refocusWindow();
    await screen.findByText("Round 3: Rome's battle turn");
    expect(screen.queryByRole("button", { name: /^Notifications \(/ })).not.toBeInTheDocument();
  });

  it.each(["North", "East", "South", "West", "Centre"] as const)("shows the %s section of the Deployment tab when its notification is clicked", async (area) => {
    const scrollIntoView = vi.fn();
    Element.prototype.scrollIntoView = scrollIntoView;
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ battleId: BATTLE_ID, undeployedUnits: [undeployedUnit(501, area)] }));
    renderScreen();

    fireEvent.click(await screen.findByRole("tab", { name: "Notifications" }));
    fireEvent.click(screen.getByRole("button", { name: /Settler \(501\)$/ }));

    expect(screen.getByRole("tab", { selected: true })).toHaveTextContent("Deployment");
    expect(scrollIntoView.mock.contexts).toEqual([screen.getByRole("region", { name: `${area} deployment` })]);
  });

  it("has the campaign's prompts read again when the map closes, since they count the Units that can still move", () => {
    const possibleActionsKey = campaignPossibleActionsKey(1, 10);
    queryClient.setQueryData(possibleActionsKey, { isYourTurn: true, possibleActions: [MOVABLE_UNIT] });
    const { unmount } = renderScreen();

    unmount();

    expect(queryClient.getQueryState(possibleActionsKey)?.isInvalidated).toBe(true);
  });

  it("shows no turn for a map with no Battle the player is fighting", async () => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap());
    renderScreen();
    await screen.findByTestId("gameplay-area");

    expect(screen.queryByRole("button", { name: "End Battle Turn" })).not.toBeInTheDocument();
    expect(getCurrentBattleTurnMock).not.toHaveBeenCalled();
  });

  it("drops the turn quietly once the Battle is over", async () => {
    renderScreen();
    await findEndButton();

    getCurrentBattleTurnMock.mockRejectedValue(new ApiError("Battle Id 42 has no battle Turn in progress.", 404, undefined));
    await refocusWindow();

    await waitFor(() => expect(screen.queryByRole("button", { name: "End Battle Turn" })).not.toBeInTheDocument());
    expect(screen.queryByText(/battle turn$/)).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it.each([
    { change: "passes to another player", read: () => Promise.resolve(ROMAN_TURN) },
    { change: "ends with the Battle", read: () => Promise.reject(new ApiError("Battle Id 42 has no battle Turn in progress.", 404, undefined)) },
  ])("has the campaign map, which marks battles, read again when the turn $change", async ({ read }) => {
    const tilesKey = playerCampaignTilesKey(1, 10);
    queryClient.setQueryData(tilesKey, { tiles: [] });
    renderScreen();
    await findEndButton();
    expect(queryClient.getQueryState(tilesKey)?.isInvalidated).toBe(false);

    getCurrentBattleTurnMock.mockImplementation(read);
    await refocusWindow();

    await waitFor(() => expect(queryClient.getQueryState(tilesKey)?.isInvalidated).toBe(true));
  });

  it("offers a retry when the turn cannot be read", async () => {
    getCurrentBattleTurnMock.mockRejectedValueOnce(new ApiError("Network Error", 0, undefined));
    renderScreen();

    expect(await screen.findByRole("alert")).toHaveTextContent("Network Error");

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(await findEndButton()).toBeEnabled();
  });

  it("ends the turn, then shows the next one with a fresh map and campaign prompts", async () => {
    const possibleActionsKey = campaignPossibleActionsKey(1, 10);
    queryClient.setQueryData(possibleActionsKey, { isYourTurn: true, possibleActions: [MOVABLE_UNIT] });
    renderScreen();
    await findEndButton();

    getCurrentBattleTurnMock.mockResolvedValue(ROMAN_TURN);
    await pressEndTurn();

    expect(await screen.findByText("Round 3: Rome's battle turn")).toBeInTheDocument();
    expect(postEndBattleTurnMock).toHaveBeenCalledExactlyOnceWith(BATTLE_ID, false);
    expect(openToast).toHaveBeenCalledExactlyOnceWith("Battle turn ended.", "success");
    await waitFor(() => expect(getPlayerBattleMapMock).toHaveBeenCalledTimes(2));
    expect(queryClient.getQueryState(possibleActionsKey)?.isInvalidated).toBe(true);
  });

  it("warns about Units that can still move, and ends the turn on the second press", async () => {
    postEndBattleTurnMock.mockResolvedValueOnce({ turnEnded: false, possibleActions: [MOVABLE_UNIT] });
    renderScreen();

    await pressEndTurn();
    await waitFor(() => expect(openToast).toHaveBeenCalledWith("One unit can still move. Press End Battle Turn again to end anyway.", "warning"));

    await pressEndTurn();
    await waitFor(() => expect(postEndBattleTurnMock).toHaveBeenLastCalledWith(BATTLE_ID, true));
  });

  it("warns about Forces waiting to be deployed before asking the server, which would end the turn", async () => {
    getPlayerBattleMapMock.mockResolvedValue(playerBattleMap({ battleId: BATTLE_ID, units: [], observers: [], undeployedUnits: [undeployedUnit(501, "West")] }));
    renderScreen();

    await pressEndTurn();
    expect(openToast).toHaveBeenCalledExactlyOnceWith("You still have forces to deploy. Press End Battle Turn again to end anyway.", "warning");
    expect(postEndBattleTurnMock).not.toHaveBeenCalled();

    await pressEndTurn();
    await waitFor(() => expect(postEndBattleTurnMock).toHaveBeenCalledExactlyOnceWith(BATTLE_ID, true));
  });

  it("warns again on a later turn", async () => {
    postEndBattleTurnMock.mockResolvedValue({ turnEnded: false, possibleActions: [MOVABLE_UNIT] });
    renderScreen();
    await pressEndTurn();
    await waitFor(() => expect(openToast).toHaveBeenCalledOnce());

    getCurrentBattleTurnMock.mockResolvedValue({ ...OWN_TURN, roundNumber: 4 });
    await refocusWindow();
    await screen.findByText("Round 4: your battle turn");
    await pressEndTurn();

    await waitFor(() => expect(postEndBattleTurnMock).toHaveBeenCalledTimes(2));
    expect(postEndBattleTurnMock).toHaveBeenLastCalledWith(BATTLE_ID, false);
  });

  it("says why the turn could not be ended, and reads whose turn it is again", async () => {
    postEndBattleTurnMock.mockRejectedValue(new Error("The Turn has already ended."));
    renderScreen();
    await findEndButton();

    getCurrentBattleTurnMock.mockResolvedValue(ROMAN_TURN);
    await pressEndTurn();

    expect(await screen.findByText("Round 3: Rome's battle turn")).toBeInTheDocument();
    expect(openToast).toHaveBeenCalledExactlyOnceWith("The Turn has already ended.", "danger");
  });

  it("reads the map again on refocus only when the turn has passed", async () => {
    getCurrentBattleTurnMock.mockResolvedValue(ROMAN_TURN);
    renderScreen();
    await findEndButton();

    await refocusWindow();
    await waitFor(() => expect(getCurrentBattleTurnMock).toHaveBeenCalledTimes(2));
    expect(getPlayerBattleMapMock).toHaveBeenCalledOnce();

    getCurrentBattleTurnMock.mockResolvedValue(OWN_TURN);
    await refocusWindow();

    await waitFor(() => expect(getPlayerBattleMapMock).toHaveBeenCalledTimes(2));
    expect(await findEndButton()).toBeEnabled();
  });
});
