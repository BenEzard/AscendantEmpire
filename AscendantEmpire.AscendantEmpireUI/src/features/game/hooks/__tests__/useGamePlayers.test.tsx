import type { ReactNode } from "react";
import { act, renderHook, waitFor } from "@testing-library/react";
import { focusManager, QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { getGamePlayers } from "@/features/game/api/gamePlayersApi";
import { useGamePlayersQuery } from "../useGamePlayers";

vi.mock("@/features/game/api/gamePlayersApi", () => ({
  getGamePlayers: vi.fn(),
}));

const getGamePlayersMock = vi.mocked(getGamePlayers);

describe("useGamePlayersQuery", () => {
  afterEach(() => focusManager.setFocused(undefined));

  it("refetches on focus even while the list counts as fresh, since somebody may have introduced themselves moments ago", async () => {
    getGamePlayersMock.mockResolvedValue([]);
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: 60_000 } } });
    const wrapper = ({ children }: { children: ReactNode }) => <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>;

    const { result } = renderHook(() => useGamePlayersQuery(1, 7, true), { wrapper });
    await waitFor(() => expect(result.current.isSuccess).toBe(true));

    act(() => {
      focusManager.setFocused(false);
      focusManager.setFocused(true);
    });

    await waitFor(() => expect(getGamePlayersMock).toHaveBeenCalledTimes(2));
  });
});
