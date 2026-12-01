import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useAnchoredOverlay } from "@/hooks/useAnchoredOverlay";
import type { PlayerAsset, PlayerAssetMetaCategory } from "@/features/game/api/playerAssetsApi";
import { mapMetaCategoryToTickerCategories } from "../assets/tickers/mapPlayerAssets";
import type { AssetTickerData } from "../assets/tickers/AssetTickerCollection";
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
   * window before the first load, and the one after the query key changes, cannot close a panel that was legitimately opened.
   */
  useEffect(() => {
    if (data == null || openMetaCategoryCode == null || openMetaCategory != null) {
      return;
    }

    setOpenMetaCategoryCode(null);
  }, [data, openMetaCategoryCode, openMetaCategory]);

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

  // Close the open panel when clicking outside of it (and outside its own button).
  useEffect(() => {
    if (openMetaCategoryCode == null) {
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
  }, [openMetaCategoryCode]);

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

  // Every ticker in the open panel, which is what the asset-manager dialog picks from — it is opened by clicking one of them.
  const allOpenPanelTickers = useMemo<AssetTickerData[]>(() => {
    const result: AssetTickerData[] = [];
    for (const category of openCategories) {
      if (category.type === "grouped-assets") {
        for (const group of category.tickerGroups) {
          result.push(...group.tickers);
        }
      } else if (category.type === "standalone-assets") {
        result.push(...category.assets);
      }
    }
    return result;
  }, [openCategories]);

  return {
    metaCategories,
    openMetaCategoryCode,
    openMetaCategory,
    openCategories,
    openPanelIsClickable,
    toggleAssetPanel,
    reorderGroupTickers,
    overlayRef,
    overlayTop,
    overlayLeft,
    allOpenPanelTickers,
    showAssetManager,
    setShowAssetManager,
    assetManagerSelectedId,
    setAssetManagerSelectedId,
  };
}
