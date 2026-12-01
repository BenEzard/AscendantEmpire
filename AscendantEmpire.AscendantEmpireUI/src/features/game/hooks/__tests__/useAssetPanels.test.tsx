import type { ReactNode } from "react";
import { act, renderHook, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { getPlayerAssets, type PlayerAssetMetaCategory } from "@/features/game/api/playerAssetsApi";
import { assetToolbarButtonDomId, useAssetPanels } from "../useAssetPanels";
import { playerAssetsKey } from "../usePlayerAssets";

vi.mock("@/features/game/api/playerAssetsApi", () => ({
  getPlayerAssets: vi.fn(),
}));

const GAME_ID = 1;
const PLAYER_ID = 7;

const getPlayerAssetsMock = vi.mocked(getPlayerAssets);

function wrapper({ children }: { children: ReactNode }) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>;
}

function aMetaCategory(code: string, categoryCode: string): PlayerAssetMetaCategory {
  return {
    id: code.length,
    code,
    displayName: code,
    iconPath: "",
    sortOrder: 1,
    categories: [
      {
        id: categoryCode.length,
        code: categoryCode,
        displayName: categoryCode,
        categoryType: "StandaloneAssets",
        sortOrder: 1,
        groups: [],
        assets: [
          {
            id: 1,
            code: `${categoryCode}.One`,
            displayName: `${categoryCode} One`,
            description: null,
            iconPath: "",
            isGradedAsset: false,
            assetGrade: "None",
            sortOrder: 1,
            neverLuxury: false,
            obsoleteInRounds: null,
            amount: 0,
            amountAddedPerTurn: 0,
            hasStrategicReserve: false,
            isImported: false,
            isExported: false,
            demandNotMet: false,
            isLuxury: false,
          },
        ],
      },
    ],
  };
}

const TREE = [aMetaCategory("Alpha", "AlphaCategory"), aMetaCategory("Beta", "BetaCategory")];

function renderPanels(gameId: number | undefined = GAME_ID, playerId: number | undefined = PLAYER_ID, enabled = true) {
  return renderHook(() => useAssetPanels({ gameId, playerId, enabled }), { wrapper });
}

/**
 * RS-12: the toolbar holds one button per meta-category and only one panel is open at a time, so what is open — and what that panel shows — is the
 * behaviour worth pinning. The tree itself is never asked for before a game is open.
 */
describe("useAssetPanels", () => {
  beforeEach(() => {
    getPlayerAssetsMock.mockReset();
    getPlayerAssetsMock.mockResolvedValue(TREE);
  });

  it("does not ask the server for a tree before a game is open", () => {
    renderPanels(undefined, undefined, false);

    expect(getPlayerAssetsMock).not.toHaveBeenCalled();
  });

  it("opens a meta-category's panel and shows only that meta-category's categories", async () => {
    const { result } = renderPanels();
    await waitFor(() => expect(result.current.metaCategories).toHaveLength(2));

    act(() => result.current.toggleAssetPanel("Beta"));

    expect(result.current.openMetaCategoryCode).toBe("Beta");
    expect(result.current.openCategories.map((category) => category.code)).toEqual(["BetaCategory"]);
    expect(result.current.allOpenPanelTickers.map((ticker) => ticker.code)).toEqual(["BetaCategory.One"]);
  });

  it("closes the open panel when its meta-category drops out of the tree", async () => {
    // The server withholds a meta-category once nothing visible sits beneath it, which can happen to the one whose panel is open. GameUI renders the
    // panel only while openMetaCategory is set, so that is what has to fall away with it.
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    const { result } = renderHook(() => useAssetPanels({ gameId: GAME_ID, playerId: PLAYER_ID, enabled: true }), {
      wrapper: ({ children }) => <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>,
    });

    await waitFor(() => expect(result.current.metaCategories).toHaveLength(2));
    act(() => result.current.toggleAssetPanel("Alpha"));
    expect(result.current.openMetaCategory?.code).toBe("Alpha");

    act(() => {
      queryClient.setQueryData(playerAssetsKey(GAME_ID, PLAYER_ID), [TREE[1]]);
    });

    // Awaited rather than asserted outright: react-query notifies its observers on a microtask, which a synchronous act does not flush.
    await waitFor(() => expect(result.current.openMetaCategory).toBeNull());
    expect(result.current.openCategories).toHaveLength(0);

    // The code has to go with it. Left behind, it re-opens the panel unasked on a later refetch that restores the meta-category, at the coordinates
    // the overlay captured before the button moved.
    expect(result.current.openMetaCategoryCode).toBeNull();
  });

  it("does not re-open the panel when a dropped meta-category comes back", async () => {
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    const { result } = renderHook(() => useAssetPanels({ gameId: GAME_ID, playerId: PLAYER_ID, enabled: true }), {
      wrapper: ({ children }) => <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>,
    });

    await waitFor(() => expect(result.current.metaCategories).toHaveLength(2));
    act(() => result.current.toggleAssetPanel("Alpha"));

    act(() => {
      queryClient.setQueryData(playerAssetsKey(GAME_ID, PLAYER_ID), [TREE[1]]);
    });
    await waitFor(() => expect(result.current.openMetaCategory).toBeNull());

    act(() => {
      queryClient.setQueryData(playerAssetsKey(GAME_ID, PLAYER_ID), TREE);
    });

    await waitFor(() => expect(result.current.metaCategories).toHaveLength(2));
    expect(result.current.openMetaCategory).toBeNull();
  });

  it("reports the Society panel as unclickable, and an ordinary one as clickable", async () => {
    // Society's figures are population counts with nothing behind them to manage, so its tickers are shown without a click handler.
    getPlayerAssetsMock.mockResolvedValue([...TREE, aMetaCategory("Society", "Society.Population")]);

    const { result } = renderPanels();
    await waitFor(() => expect(result.current.metaCategories).toHaveLength(3));

    act(() => result.current.toggleAssetPanel("Society"));
    expect(result.current.openPanelIsClickable).toBe(false);

    act(() => result.current.toggleAssetPanel("Alpha"));
    expect(result.current.openPanelIsClickable).toBe(true);
  });

  it("closes the panel when its own button is toggled again", async () => {
    const { result } = renderPanels();
    await waitFor(() => expect(result.current.metaCategories).toHaveLength(2));

    act(() => result.current.toggleAssetPanel("Alpha"));
    act(() => result.current.toggleAssetPanel("Alpha"));

    expect(result.current.openMetaCategoryCode).toBeNull();
    expect(result.current.openCategories).toEqual([]);
  });

  it("leaves only the newly clicked panel open when another one already is", async () => {
    const { result } = renderPanels();
    await waitFor(() => expect(result.current.metaCategories).toHaveLength(2));

    act(() => result.current.toggleAssetPanel("Alpha"));
    act(() => result.current.toggleAssetPanel("Beta"));

    expect(result.current.openMetaCategoryCode).toBe("Beta");
  });

  it("closes the open panel on a pointer press outside it, but not on its own button", async () => {
    // Stand-ins for the two toolbar buttons: the handler only reads the event target, and looks the open one up by the id the toolbar gives it.
    const alphaButton = document.createElement("button");
    alphaButton.id = assetToolbarButtonDomId("Alpha");
    const elsewhere = document.createElement("div");
    document.body.append(alphaButton, elsewhere);

    const { result } = renderPanels();
    await waitFor(() => expect(result.current.metaCategories).toHaveLength(2));
    act(() => result.current.toggleAssetPanel("Alpha"));

    // MouseEvent rather than PointerEvent, which jsdom does not construct.
    act(() => {
      alphaButton.dispatchEvent(new MouseEvent("pointerdown", { bubbles: true }));
    });
    expect(result.current.openMetaCategoryCode).toBe("Alpha");

    act(() => {
      elsewhere.dispatchEvent(new MouseEvent("pointerdown", { bubbles: true }));
    });
    expect(result.current.openMetaCategoryCode).toBeNull();

    alphaButton.remove();
    elsewhere.remove();
  });
});

describe("assetToolbarButtonDomId", () => {
  it("slugs a PascalCase meta-category code into a usable DOM id", () => {
    expect(assetToolbarButtonDomId("ConstructionMaterials")).toBe("toolbar-btn-asset-constructionmaterials");
  });
});
