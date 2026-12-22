import { useCallback, useLayoutEffect, useRef, useState } from "react";
import type { BattleMapChoice, BattleMapTile } from "../types/BattleMapTypes";

/** Where the campaign map was scrolled to: the page moves it up and down, its own container moves it sideways. */
interface ScrollPosition {
  pageX: number;
  pageY: number;
  gridLeft: number;
  gridTop: number;
}

/**
 * Owns which tile's Battle Map the Map Editor is asking about or showing, and puts the campaign map's scroll position back afterwards.
 */
export function useBattleMapSession() {
  const [choosingTile, setChoosingTile] = useState<BattleMapTile | null>(null);
  const [openTile, setOpenTile] = useState<BattleMapTile | null>(null);
  const [lastChoice, setLastChoice] = useState<BattleMapChoice | null>(null);

  const campaignGridRef = useRef<HTMLDivElement>(null);
  const savedScroll = useRef<ScrollPosition | null>(null);

  const viewBattleMap = (choice: BattleMapChoice) => {
    savedScroll.current = {
      pageX: window.scrollX,
      pageY: window.scrollY,
      gridLeft: campaignGridRef.current?.scrollLeft ?? 0,
      gridTop: campaignGridRef.current?.scrollTop ?? 0,
    };

    setLastChoice(choice);
    setOpenTile(choosingTile);
    setChoosingTile(null);
  };

  const closeBattleMap = useCallback(() => {
    setChoosingTile(null);
    setOpenTile(null);
  }, []);

  const isOpen = openTile != null;

  // Hiding the campaign map changes the page's height, so the browser does not keep the position itself.
  useLayoutEffect(() => {
    if (isOpen) {
      window.scrollTo(0, 0);
      return;
    }

    const saved = savedScroll.current;

    if (saved == null) {
      return;
    }

    savedScroll.current = null;
    window.scrollTo(saved.pageX, saved.pageY);

    if (campaignGridRef.current) {
      campaignGridRef.current.scrollLeft = saved.gridLeft;
      campaignGridRef.current.scrollTop = saved.gridTop;
    }
  }, [isOpen]);

  return { choosingTile, setChoosingTile, openTile, lastChoice, setLastChoice, viewBattleMap, closeBattleMap, campaignGridRef };
}
