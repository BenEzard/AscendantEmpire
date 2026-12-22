import { useCallback, useLayoutEffect, useRef, type RefObject } from "react";

/** Where a map was scrolled to: the page moves it up and down, its own container moves it sideways. */
interface ScrollPosition {
  pageX: number;
  pageY: number;
  gridLeft: number;
  gridTop: number;
}

/**
 * Puts a map's scroll position back after something else has been shown in its place.
 *
 * Call `rememberScroll` before hiding the map: hiding it changes the page's height, so the browser does not keep the position itself.
 */
export function useMapScrollMemory(isMapHidden: boolean, gridRef: RefObject<HTMLDivElement | null>): { rememberScroll: () => void } {
  const savedScroll = useRef<ScrollPosition | null>(null);

  const rememberScroll = useCallback(() => {
    savedScroll.current = {
      pageX: window.scrollX,
      pageY: window.scrollY,
      gridLeft: gridRef.current?.scrollLeft ?? 0,
      gridTop: gridRef.current?.scrollTop ?? 0,
    };
  }, [gridRef]);

  useLayoutEffect(() => {
    if (isMapHidden) {
      window.scrollTo(0, 0);
      return;
    }

    const saved = savedScroll.current;

    if (saved == null) {
      return;
    }

    savedScroll.current = null;
    window.scrollTo(saved.pageX, saved.pageY);

    if (gridRef.current) {
      gridRef.current.scrollLeft = saved.gridLeft;
      gridRef.current.scrollTop = saved.gridTop;
    }
  }, [isMapHidden, gridRef]);

  return { rememberScroll };
}
