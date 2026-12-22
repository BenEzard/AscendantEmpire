import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useAnchoredOverlay } from "@/hooks/useAnchoredOverlay";
import type { PlayerAsset, PlayerAssetMetaCategory } from "@/features/game/api/playerAssetsApi";
import { mapMetaCategoryToTickerCategories } from "../assets/tickers/mapPlayerAssets";
import type { AssetCategoryData, AssetTickerData } from "../assets/tickers/AssetTickerCollection";
import { playerAssetsKey, usePlayerAssetsQuery } from "./usePlayerAssets";

/**
 * DOM id of one meta-category's toolbar button: its panel anchors to that button, and the outside-click check exempts it.
 *
 * Meta-category codes are PascalCase, so the code is slugged rather than interpolated raw.
 */
export function assetToolbarButtonDomId(metaCategoryCode: string): string {
  return `toolbar-btn-asset-${metaCategoryCode.toLowerCase().replace(/[^a-z0-9]+/g, "-")}`;
}

const ASSET_OVERLAY_OFFSET_Y = 20;

/**
 * Meta-categories whose tickers are shown but not clickable.
 *
 * Clicking a ticker opens the asset manager, and Society's figures are population counts with nothing to manage behind them — no distribution, no
 * trade, no production. Listed by code rather than flagged in the catalogue: one panel is a case, not yet a rule.
 */
const UNCLICKABLE_META_CATEGORY_CODES: ReadonlySet<string> = new Set(["Society"]);

/** Stable empty list for the render before the query lands, so the toolbar's memo is not rebuilt every render while it is loading. */
const EMPTY_META_CATEGORIES: PlayerAssetMetaCategory[] = [];

/** Every ticker a mapped panel holds, in panel order, across both arms of a category. */
function flattenCategoryTickers(categories: AssetCategoryData[]): AssetTickerData[] {
  const tickers: AssetTickerData[] = [];

  for (const category of categories) {
    if (category.type === "grouped-assets") {
      for (const group of category.tickerGroups) {
        tickers.push(...group.tickers);
      }
    } else if (category.type === "standalone-assets") {
      tickers.push(...category.assets);
    }
  }

  return tickers;
}

interface UseAssetPanelsArgs {
  gameId: number | undefined;
  playerId: number | undefined;
  /** Whether a game is open at all — the same gate every other game query uses. */
  enabled: boolean;
}

/**
 * Owns the Assets toolbar group and its panels: the Player's unlocked meta-categories, which one panel is open, that panel's anchored position and
 * outside-click dismissal, and the asset-manager dialog state.
 *
 * One panel is open at a time, keyed by meta-category code. The panel is built from the open meta-category alone, so opening a different button shows
 * a different set of categories from the same cached tree rather than refetching.
 */
export function useAssetPanels({ gameId, playerId, enabled }: UseAssetPanelsArgs) {
  const queryClient = useQueryClient();
  const { data } = usePlayerAssetsQuery(gameId, playerId, enabled);
  const metaCategories = data ?? EMPTY_META_CATEGORIES;

  const [openMetaCategoryCode, setOpenMetaCategoryCode] = useState<string | null>(null);
  const [showAssetManager, setShowAssetManager] = useState(false);
  const [assetManagerSelectedId, setAssetManagerSelectedId] = useState<string | null>(null);
  const overlayRef = useRef<HTMLDivElement | null>(null);

  // Null when the open code no longer matches anything, which closes the panel implicitly if a meta-category is lost between refetches.
  const openMetaCategory = useMemo(
    () => metaCategories.find((metaCategory) => metaCategory.code === openMetaCategoryCode) ?? null,
    [metaCategories, openMetaCategoryCode],
  );

  /**
   * Forgets the open code once a loaded tree no longer holds it.
   *
   * The API withholds a meta-category whose panel would be empty, so the one the Player has open can be taken away under them mid-game. Clearing
   * the memo alone would leave the code behind, and a later refetch that restored the meta-category would re-open the panel nobody asked for — at
   * the coordinates `useAnchoredOverlay` captured before the button moved, since neither of its inputs would have changed. Guarded on `data` so the
   * window before the first load, and the one after the query key changes, cannot close a panel that was legitimately opened. Done during render, so
   * the stale code never outlives the render that lost it.
   */
  if (data != null && openMetaCategoryCode != null && openMetaCategory == null) {
    setOpenMetaCategoryCode(null);
  }

  // Only the open panel is mapped, and only when the tree's identity changes: react-query's structural sharing holds it across a refetch that
  // returned the same data.
  const openCategories = useMemo(
    () => (openMetaCategory != null ? mapMetaCategoryToTickerCategories(openMetaCategory) : []),
    [openMetaCategory],
  );

  // Read by the panel, which withholds its click handler rather than disabling the buttons: a ticker with no handler also loses the pointer cursor
  // and the hover highlight, so it reads as a figure instead of a control.
  const openPanelIsClickable = openMetaCategoryCode == null || !UNCLICKABLE_META_CATEGORY_CODES.has(openMetaCategoryCode);

  const { top: overlayTop, left: overlayLeft } = useAnchoredOverlay(
    openMetaCategoryCode != null ? assetToolbarButtonDomId(openMetaCategoryCode) : "",
    openMetaCategoryCode != null,
    ASSET_OVERLAY_OFFSET_Y,
  );

  /**
   * Closes the open panel when pressing outside of it (and outside its own button).
   *
   * Suspended while the asset-manager dialog is up. The dialog is a modal rendered elsewhere in the DOM, so every press inside it — switching page,
   * working a slider, opening the asset dropdown — reads as a press outside the panel, and the first one would close the panel the dialog was opened
   * from. The modal's own backdrop covers whatever the panel sits over, so there is nothing left for an outside press to mean until it goes away.
   */
  useEffect(() => {
    if (openMetaCategoryCode == null || showAssetManager) {
      return;
    }

    const openButtonDomId = assetToolbarButtonDomId(openMetaCategoryCode);

    const onPointerDown = (e: PointerEvent) => {
      const target = e.target;
      if (!(target instanceof Node)) {
        return;
      }

      const overlayEl = overlayRef.current;
      if (overlayEl && overlayEl.contains(target)) {
        return;
      }

      const buttonEl = document.getElementById(openButtonDomId);
      if (buttonEl && buttonEl.contains(target)) {
        return;
      }

      setOpenMetaCategoryCode(null);
    };

    // Capture phase so we close even if inner elements stop propagation.
    document.addEventListener("pointerdown", onPointerDown, true);
    return () => document.removeEventListener("pointerdown", onPointerDown, true);
  }, [openMetaCategoryCode, showAssetManager]);

  /**
   * Opens a meta-category's panel, or closes it if it is already the open one.
   *
   * The functional updater is load-bearing now that there are several buttons. Only the open panel's own button is exempt from the outside-click
   * handler, so clicking a different button closes the open panel first (capture-phase pointerdown runs before the button's click) and then this
   * runs. Reading `openMetaCategoryCode` from the render scope instead would toggle against a value that may already be stale.
   */
  const toggleAssetPanel = useCallback((metaCategoryCode: string) => {
    setOpenMetaCategoryCode((previous) => (previous === metaCategoryCode ? null : metaCategoryCode));
  }, []);

  /**
   * Opens the asset-manager dialog on one asset, closing the panel the ticker was clicked in.
   *
   * All three pieces of state move together, so this lives here rather than being assembled at the call site. Closing the panel is safe because the
   * dialog picks from `manageableTickers` rather than from the panel: a panel scoped list would lose its contents and the dialog its selection.
   *
   * The panel does not come back when the dialog closes — its toolbar button re-opens it. A panel restored under a player who has moved on is the
   * more surprising of the two behaviours, and the modal covers it while it is up either way.
   *
   * Takes null for a ticker the catalogue gave no code, which the dialog shows as its placeholder rather than refusing to open.
   */
  const openAssetManager = useCallback((assetCode: string | null) => {
    setAssetManagerSelectedId(assetCode);
    setOpenMetaCategoryCode(null);
    setShowAssetManager(true);
  }, []);

  /** Closes the open panel and the asset manager, for when the screen under them is about to change. */
  const closeAll = useCallback(() => {
    setOpenMetaCategoryCode(null);
    setShowAssetManager(false);
  }, []);

  /**
   * Re-orders one group's assets after a drag, by patching the cached tree rather than holding an order of its own.
   *
   * The order is the assets' intended usage order, and nothing persists it yet, so any refetch — the end of a turn, the window regaining focus —
   * discards it. A later ticket stores it on the player tables.
   */
  const reorderGroupTickers = useCallback(
    ({ categoryCode, groupCode, tickers }: { categoryCode: string; groupCode: string; tickers: AssetTickerData[] }) => {
      queryClient.setQueryData<PlayerAssetMetaCategory[]>(playerAssetsKey(gameId, playerId), (previous) => {
        if (previous == null) {
          return previous;
        }

        return previous.map((metaCategory) => ({
          ...metaCategory,
          categories: metaCategory.categories.map((category) => {
            if (category.code !== categoryCode) {
              return category;
            }

            return {
              ...category,
              groups: category.groups.map((group) => {
                if (group.code !== groupCode) {
                  return group;
                }

                // Rebuilt from the dragged order by code. Anything the drag did not name keeps its place at the end, so an order that arrived from a
                // stale render cannot drop an asset out of the group.
                const assetsByCode = new Map(group.assets.map((asset) => [asset.code, asset]));
                const reordered: PlayerAsset[] = [];

                for (const ticker of tickers) {
                  const asset = assetsByCode.get(ticker.code);
                  if (asset != null) {
                    reordered.push(asset);
                    assetsByCode.delete(ticker.code);
                  }
                }

                return { ...group, assets: [...reordered, ...assetsByCode.values()] };
              }),
            };
          }),
        }));
      });
    },
    [queryClient, gameId, playerId],
  );

  /**
   * Every ticker the asset-manager dialog can be pointed at: the whole tree bar the meta-categories nothing can be managed under.
   *
   * The dialog is opened by clicking a ticker in one panel, but its dropdown then switches freely between assets, so it picks from the tree rather
   * than from the panel it came from — a panel-scoped list offered the player one meta-category's assets, and nothing at all once that panel closed.
   * An unclickable meta-category is left out because its tickers have no way into the dialog of their own.
   */
  const manageableTickers = useMemo<AssetTickerData[]>(() => {
    const tickers: AssetTickerData[] = [];

    for (const metaCategory of metaCategories) {
      if (UNCLICKABLE_META_CATEGORY_CODES.has(metaCategory.code)) {
        continue;
      }

      tickers.push(...flattenCategoryTickers(mapMetaCategoryToTickerCategories(metaCategory)));
    }

    return tickers;
  }, [metaCategories]);

  return {
    metaCategories,
    openMetaCategoryCode,
    openMetaCategory,
    openCategories,
    openPanelIsClickable,
    toggleAssetPanel,
    openAssetManager,
    closeAll,
    reorderGroupTickers,
    overlayRef,
    overlayTop,
    overlayLeft,
    manageableTickers,
    showAssetManager,
    setShowAssetManager,
    assetManagerSelectedId,
    setAssetManagerSelectedId,
  };
}
