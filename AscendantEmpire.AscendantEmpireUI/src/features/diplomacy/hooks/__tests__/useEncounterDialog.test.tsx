import type { ReactNode } from "react";
import { act, renderHook, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import type { Encounter } from "../../api/encountersApi";
import { useEncounterDialog } from "../useEncounterDialog";

const getOpenEncounters = vi.hoisted(() => vi.fn());
const answerEncounter = vi.hoisted(() => vi.fn());
const makeContact = vi.hoisted(() => vi.fn());
const initiateBattle = vi.hoisted(() => vi.fn());
const getCurrentCampaignTurn = vi.hoisted(() => vi.fn());

vi.mock("../../api/encountersApi", () => ({ getOpenEncounters, answerEncounter }));
vi.mock("../../api/makeContactApi", () => ({ makeContact }));
vi.mock("@/features/game/api/initiateBattleApi", () => ({ initiateBattle }));
vi.mock("@/features/game/api/turnApi", () => ({ getCurrentCampaignTurn }));

const PLAYER_ID = 10;

function encounter(campaignMapTileId: number): Encounter {
  return {
    campaignMapTileId,
    xCoord: 4,
    yCoord: 1,
    ownUnitInstanceIds: [7, 8],
    attackingUnitInstanceIds: [7],
    enemyPlayerIds: [2],
    isSpottedByEnemy: false,
    options: ["MakeContact", "Attack", "RemainHidden"],
  };
}

async function renderEncounterDialog() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const openToast = vi.fn();
  const onIntroduced = vi.fn();

  const { result } = renderHook(() => useEncounterDialog({ gameId: 1, playerId: PLAYER_ID, enabled: true, openToast, onIntroduced }), {
    wrapper: ({ children }: { children: ReactNode }) => <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>,
  });

  await waitFor(() => expect(getCurrentCampaignTurn).toHaveBeenCalled());

  return { result, openToast, onIntroduced };
}

describe("useEncounterDialog", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    getCurrentCampaignTurn.mockResolvedValue({ playerId: PLAYER_ID, currentRoundNumber: 3 });
    getOpenEncounters.mockResolvedValue([encounter(112)]);
    answerEncounter.mockResolvedValue(undefined);
    makeContact.mockResolvedValue({ introducedPlayerIds: [2] });
    initiateBattle.mockResolvedValue({ battleId: 9, campaignMapTileId: 112 });
  });

  it("asks nothing during another player's turn", async () => {
    getCurrentCampaignTurn.mockResolvedValue({ playerId: 2, currentRoundNumber: 3 });

    const { result } = await renderEncounterDialog();
    await act(async () => {});

    expect(getOpenEncounters).not.toHaveBeenCalled();
    expect(result.current.encounter).toBeNull();
  });

  /** Only the peoples sharing the tile are introduced, unlike the toolbar, which reaches neighbours too. */
  it("makes contact with every force on the tile, for that tile alone", async () => {
    const { result, onIntroduced } = await renderEncounterDialog();
    await waitFor(() => expect(result.current.encounter).not.toBeNull());

    await act(async () => result.current.choose("MakeContact"));

    await waitFor(() => expect(onIntroduced).toHaveBeenCalledWith([2]));
    expect(makeContact).toHaveBeenCalledWith({ unitInstanceIds: [7, 8], onlyOnSharedTile: true });
  });

  it("attacks with only the forces that can", async () => {
    const { result } = await renderEncounterDialog();
    await waitFor(() => expect(result.current.encounter).not.toBeNull());

    await act(async () => result.current.choose("Attack"));

    await waitFor(() => expect(initiateBattle).toHaveBeenCalledWith([7]));
  });

  it.each(["RemainHidden", "LeaveBe"] as const)("answers the tile and moves on to the next one: %s", async (option) => {
    getOpenEncounters.mockResolvedValueOnce([encounter(112), encounter(113)]).mockResolvedValue([encounter(113)]);

    const { result } = await renderEncounterDialog();
    await waitFor(() => expect(result.current.encounter?.campaignMapTileId).toBe(112));

    await act(async () => result.current.choose(option));

    await waitFor(() => expect(result.current.encounter?.campaignMapTileId).toBe(113));
    expect(answerEncounter).toHaveBeenCalledWith(112);
  });

  it("shows the server's message and reads the encounters again when a choice is refused", async () => {
    makeContact.mockRejectedValue(new Error("There is nobody here to meet."));

    const { result } = await renderEncounterDialog();
    await waitFor(() => expect(result.current.encounter).not.toBeNull());

    await act(async () => result.current.choose("MakeContact"));

    await waitFor(() => expect(result.current.error).toBe("There is nobody here to meet."));
    expect(result.current.encounter?.campaignMapTileId).toBe(112);
    expect(getOpenEncounters).toHaveBeenCalledTimes(2);
  });

  it("says why in a toast when the refused encounter has gone, since its dialog closes", async () => {
    makeContact.mockRejectedValue(new Error("There is nobody here to meet."));
    getOpenEncounters.mockResolvedValueOnce([encounter(112)]).mockResolvedValue([]);

    const { result, openToast } = await renderEncounterDialog();
    await waitFor(() => expect(result.current.encounter).not.toBeNull());

    await act(async () => result.current.choose("MakeContact"));

    await waitFor(() => expect(openToast).toHaveBeenCalledWith("There is nobody here to meet.", "danger"));
    expect(result.current.encounter).toBeNull();
  });

  it("keeps a dismissed encounter closed until the next step, without answering it", async () => {
    const { result } = await renderEncounterDialog();
    await waitFor(() => expect(result.current.encounter).not.toBeNull());

    act(() => result.current.dismiss());

    expect(result.current.encounter).toBeNull();
    expect(answerEncounter).not.toHaveBeenCalled();

    await act(async () => result.current.onForceStepped());

    await waitFor(() => expect(result.current.encounter?.campaignMapTileId).toBe(112));
  });
});
