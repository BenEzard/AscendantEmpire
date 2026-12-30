import type { ReactNode } from "react";
import { act, renderHook, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { getSettlementExpansionOrder, updateSettlementExpansionOrder, type ExpansionOrderUpdate, type SettlementExpansionOrder } from "@/features/settlements/api/settlementExpansionOrderApi";
import { settlementExpansionOrderKey, useSettlementExpansionOrderQuery, useUpdateSettlementExpansionOrder } from "../useSettlementExpansionOrder";

vi.mock("@/features/settlements/api/settlementExpansionOrderApi", () => ({
  getSettlementExpansionOrder: vi.fn(),
  updateSettlementExpansionOrder: vi.fn(),
}));

const GAME_ID = 1;
const PLAYER_ID = 7;
const SETTLEMENT_ID = 3;

const getMock = vi.mocked(getSettlementExpansionOrder);
const updateMock = vi.mocked(updateSettlementExpansionOrder);

function anOrder(...picks: [number, number][]): SettlementExpansionOrder {
  return {
    settlementId: SETTLEMENT_ID,
    spareWorkers: 0,
    tiles: [
      { x: 2, y: 2, order: 1, status: "Harvested", selection: "Player" },
      ...picks.map(([x, y], index) => ({ x, y, order: index + 2, status: "Planned" as const, selection: "Player" as const })),
    ],
  };
}

const ONE_TILE: ExpansionOrderUpdate = { tiles: [{ x: 3, y: 2 }], excludedTiles: [{ x: 4, y: 4 }] };
const TWO_TILES: ExpansionOrderUpdate = { tiles: [{ x: 3, y: 2 }, { x: 1, y: 1 }], excludedTiles: [] };

describe("useUpdateSettlementExpansionOrder", () => {
  let queryClient: QueryClient;

  function wrapper({ children }: { children: ReactNode }) {
    return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>;
  }

  beforeEach(() => {
    queryClient = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
    getMock.mockReset();
    updateMock.mockReset();
  });

  it("writes the saved order into the cache only from the latest save, so an earlier answer cannot undo a later click", async () => {
    let resolveFirst: (order: SettlementExpansionOrder) => void = () => undefined;
    let resolveSecond: (order: SettlementExpansionOrder) => void = () => undefined;

    updateMock
      .mockImplementationOnce(() => new Promise((resolve) => (resolveFirst = resolve)))
      .mockImplementationOnce(() => new Promise((resolve) => (resolveSecond = resolve)));

    const { result } = renderHook(() => useUpdateSettlementExpansionOrder(GAME_ID, PLAYER_ID, SETTLEMENT_ID), { wrapper });

    act(() => {
      result.current.save(ONE_TILE);
      result.current.save(TWO_TILES);
    });

    await waitFor(() => expect(updateMock).toHaveBeenCalledTimes(1));
    await act(async () => {
      resolveFirst(anOrder([3, 2]));
    });

    expect(queryClient.getQueryData(settlementExpansionOrderKey(GAME_ID, PLAYER_ID, SETTLEMENT_ID))).toBeUndefined();

    await waitFor(() => expect(updateMock).toHaveBeenCalledTimes(2));
    await act(async () => {
      resolveSecond(anOrder([3, 2], [1, 1]));
    });

    expect(queryClient.getQueryData(settlementExpansionOrderKey(GAME_ID, PLAYER_ID, SETTLEMENT_ID))).toEqual(anOrder([3, 2], [1, 1]));
  });

  /** Saves reach the server one at a time, in click order, so the server can never end up holding an earlier click than the screen shows. */
  it("does not send a save until the one before it has answered", async () => {
    let resolveFirst: (order: SettlementExpansionOrder) => void = () => undefined;

    updateMock.mockImplementationOnce(() => new Promise((resolve) => (resolveFirst = resolve))).mockResolvedValueOnce(anOrder([3, 2], [1, 1]));

    const { result } = renderHook(() => useUpdateSettlementExpansionOrder(GAME_ID, PLAYER_ID, SETTLEMENT_ID), { wrapper });

    act(() => {
      result.current.save(ONE_TILE);
      result.current.save(TWO_TILES);
    });

    await waitFor(() => expect(updateMock).toHaveBeenCalledTimes(1));
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect(updateMock).toHaveBeenCalledTimes(1);

    await act(async () => {
      resolveFirst(anOrder([3, 2]));
    });

    await waitFor(() => expect(updateMock).toHaveBeenCalledTimes(2));
  });

  /** After a failed save the screen and the server may disagree, so the order is read again from the server. */
  it("reloads the order when a save fails", async () => {
    getMock.mockResolvedValue(anOrder());
    updateMock.mockRejectedValue(new Error("400"));

    const { result } = renderHook(
      () => ({ query: useSettlementExpansionOrderQuery(GAME_ID, PLAYER_ID, SETTLEMENT_ID, true), save: useUpdateSettlementExpansionOrder(GAME_ID, PLAYER_ID, SETTLEMENT_ID) }),
      { wrapper },
    );

    await waitFor(() => expect(result.current.query.data).toBeDefined());

    act(() => {
      result.current.save.save(ONE_TILE);
    });

    await waitFor(() => expect(getMock).toHaveBeenCalledTimes(2));
  });

  /** The page stays mounted while the dialog moves to another settlement, so a save that answers late must land on the settlement it was made for. */
  it("writes a late answer under the settlement it was saved for, not the one now shown", async () => {
    let resolveSave: (order: SettlementExpansionOrder) => void = () => undefined;

    updateMock.mockImplementationOnce(() => new Promise((resolve) => (resolveSave = resolve)));

    const { result, rerender } = renderHook(({ settlementId }) => useUpdateSettlementExpansionOrder(GAME_ID, PLAYER_ID, settlementId), {
      wrapper,
      initialProps: { settlementId: SETTLEMENT_ID as number | null },
    });

    act(() => {
      result.current.save(ONE_TILE);
    });
    await waitFor(() => expect(updateMock).toHaveBeenCalledTimes(1));

    rerender({ settlementId: 9 });

    await act(async () => {
      resolveSave(anOrder([3, 2]));
    });

    await waitFor(() => expect(queryClient.getQueryData(settlementExpansionOrderKey(GAME_ID, PLAYER_ID, SETTLEMENT_ID))).toEqual(anOrder([3, 2])));
    expect(queryClient.getQueryData(settlementExpansionOrderKey(GAME_ID, PLAYER_ID, 9))).toBeUndefined();
  });

  it("sends the settlement and the tiles it was given", async () => {
    updateMock.mockResolvedValue(anOrder([3, 2]));

    const { result } = renderHook(() => useUpdateSettlementExpansionOrder(GAME_ID, PLAYER_ID, SETTLEMENT_ID), { wrapper });

    act(() => {
      result.current.save(ONE_TILE);
    });

    await waitFor(() => expect(updateMock).toHaveBeenCalledWith(SETTLEMENT_ID, ONE_TILE));
  });
});
