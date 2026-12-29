import type { ReactNode } from "react";
import { renderHook, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { postEndCampaignTurn, type EndCampaignTurnOutcome } from "@/features/game/api/turnApi";
import { playerNotificationsKey } from "@/features/notifications/hooks/useNotificationsQuery";
import { campaignPossibleActionsKey } from "../useCampaignPossibleActions";
import { useEndTurnMutation } from "../useEndTurn";
import { gamePlayersKey } from "../useGamePlayers";
import { PLAYER_BATTLE_MAP_KEY_PREFIX, playerBattleMapTilesKey } from "../usePlayerBattleMap";

vi.mock("@/features/game/api/turnApi", () => ({
  postEndCampaignTurn: vi.fn(),
}));

const GAME_ID = 1;
const PLAYER_ID = 7;

const postEndCampaignTurnMock = vi.mocked(postEndCampaignTurn);

let queryClient: QueryClient;

function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>;
}

function anOutcome(turnEnded: boolean): EndCampaignTurnOutcome {
  return { turnEnded, roundEnded: false, victoryAchievedByPlayerId: null, possibleActions: [] };
}

/**
 * G-187: the notifications digest reports the round that just closed, which ending a turn can move.
 *
 * Nothing else would refetch it in time — the query only refetches on window focus, and the player who ends the last turn of a round never leaves the tab.
 */
describe("useEndTurnMutation", () => {
  beforeEach(() => {
    queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    postEndCampaignTurnMock.mockReset();
  });

  it("refetches the notifications digest when the turn actually ends", async () => {
    postEndCampaignTurnMock.mockResolvedValue(anOutcome(true));
    const invalidateQueries = vi.spyOn(queryClient, "invalidateQueries");

    const { result } = renderHook(() => useEndTurnMutation(GAME_ID, PLAYER_ID), { wrapper });
    result.current.mutate(false);

    await waitFor(() => expect(result.current.isSuccess).toBe(true));

    expect(invalidateQueries).toHaveBeenCalledWith({ queryKey: playerNotificationsKey(GAME_ID, PLAYER_ID) });
  });

  it("refetches the players list with the digest, so somebody the digest introduces has a name and a portrait", async () => {
    postEndCampaignTurnMock.mockResolvedValue(anOutcome(true));
    const invalidateQueries = vi.spyOn(queryClient, "invalidateQueries");

    const { result } = renderHook(() => useEndTurnMutation(GAME_ID, PLAYER_ID), { wrapper });
    result.current.mutate(false);

    await waitFor(() => expect(result.current.isSuccess).toBe(true));

    expect(invalidateQueries).toHaveBeenCalledWith({ queryKey: gamePlayersKey(GAME_ID, PLAYER_ID) });
  });

  it.each([true, false])("reloads the battle map and the list of them only when the turn ends (ended: %s)", async (turnEnded) => {
    postEndCampaignTurnMock.mockResolvedValue(anOutcome(turnEnded));
    const invalidateQueries = vi.spyOn(queryClient, "invalidateQueries");

    const { result } = renderHook(() => useEndTurnMutation(GAME_ID, PLAYER_ID), { wrapper });
    result.current.mutate(false);

    await waitFor(() => expect(result.current.isSuccess).toBe(true));

    const invalidated = invalidateQueries.mock.calls.map(([filters]) => filters?.queryKey);
    const battleMapKeys = [PLAYER_BATTLE_MAP_KEY_PREFIX, playerBattleMapTilesKey(GAME_ID, PLAYER_ID)];

    expect(invalidated.filter((key) => battleMapKeys.some((battleMapKey) => JSON.stringify(battleMapKey) === JSON.stringify(key)))).toHaveLength(turnEnded ? 2 : 0);
  });

  it("keeps the Forces that have orders when the end-turn check replaces the outstanding actions, because the check does not report them", async () => {
    postEndCampaignTurnMock.mockResolvedValue(anOutcome(false));
    const forcesWithOrders = [{ id: 11 }];
    queryClient.setQueryData(campaignPossibleActionsKey(GAME_ID, PLAYER_ID), { isYourTurn: true, possibleActions: [{ id: 12 }], forcesWithOrders });

    const { result } = renderHook(() => useEndTurnMutation(GAME_ID, PLAYER_ID), { wrapper });
    result.current.mutate(false);

    await waitFor(() => expect(result.current.isSuccess).toBe(true));

    expect(queryClient.getQueryData(campaignPossibleActionsKey(GAME_ID, PLAYER_ID))).toEqual({ isYourTurn: true, possibleActions: [], forcesWithOrders });
  });

  it("leaves the digest alone when the turn did not end, because nothing on the server moved", async () => {
    postEndCampaignTurnMock.mockResolvedValue(anOutcome(false));
    const invalidateQueries = vi.spyOn(queryClient, "invalidateQueries");

    const { result } = renderHook(() => useEndTurnMutation(GAME_ID, PLAYER_ID), { wrapper });
    result.current.mutate(false);

    await waitFor(() => expect(result.current.isSuccess).toBe(true));

    expect(invalidateQueries).not.toHaveBeenCalledWith({ queryKey: playerNotificationsKey(GAME_ID, PLAYER_ID) });
  });
});
