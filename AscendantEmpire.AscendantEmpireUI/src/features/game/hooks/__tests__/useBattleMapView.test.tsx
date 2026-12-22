import { act, renderHook } from "@testing-library/react";

import { useBattleMapView, type OpenBattleMap } from "../useBattleMapView";

const BATTLE_MAP: OpenBattleMap = { x: 3, y: 4, unitId: 7 };

function renderBattleMapView(gridRef: { current: HTMLDivElement | null } = { current: null }) {
  return renderHook(({ gameId }: { gameId: number | undefined }) => useBattleMapView(gameId, gridRef), {
    initialProps: { gameId: 1 as number | undefined },
  });
}

describe("useBattleMapView", () => {
  beforeEach(() => {
    vi.spyOn(window, "scrollTo").mockImplementation(() => {});
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it("opens a battle map and goes back", () => {
    const { result } = renderBattleMapView();
    expect(result.current.battleMap).toBeNull();

    act(() => result.current.openBattleMap(BATTLE_MAP));
    expect(result.current.battleMap).toEqual(BATTLE_MAP);

    act(() => result.current.closeBattleMap());
    expect(result.current.battleMap).toBeNull();
  });

  it("puts the campaign map back where it was", () => {
    vi.stubGlobal("scrollX", 40);
    vi.stubGlobal("scrollY", 500);
    const grid = document.createElement("div");
    grid.scrollLeft = 120;
    grid.scrollTop = 60;

    const { result } = renderBattleMapView({ current: grid });

    act(() => result.current.openBattleMap(BATTLE_MAP));
    expect(window.scrollTo).toHaveBeenLastCalledWith(0, 0);

    // A hidden element loses its scroll position.
    grid.scrollLeft = 0;
    grid.scrollTop = 0;

    act(() => result.current.closeBattleMap());

    expect(window.scrollTo).toHaveBeenLastCalledWith(40, 500);
    expect(grid.scrollLeft).toBe(120);
    expect(grid.scrollTop).toBe(60);
  });

  it.each([undefined, 2])("closes when the game closes or changes (game: %s)", (nextGameId) => {
    const { result, rerender } = renderBattleMapView();
    act(() => result.current.openBattleMap(BATTLE_MAP));

    rerender({ gameId: nextGameId });

    expect(result.current.battleMap).toBeNull();
  });

  it("turns the vision check off when the map closes", () => {
    const { result } = renderBattleMapView();
    act(() => result.current.openBattleMap(BATTLE_MAP));
    act(() => result.current.toggleCheckVision());
    expect(result.current.isCheckingVision).toBe(true);

    act(() => result.current.closeBattleMap());

    expect(result.current.isCheckingVision).toBe(false);
  });
});
