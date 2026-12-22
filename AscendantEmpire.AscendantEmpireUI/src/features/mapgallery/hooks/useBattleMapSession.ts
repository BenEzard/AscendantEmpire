import { useCallback, useRef, useState } from "react";
import { useMapScrollMemory } from "@/hooks/useMapScrollMemory";
import type { BattleMapChoice, BattleMapTile } from "../types/BattleMapTypes";

/**
 * Owns which tile's Battle Map the Map Editor is asking about or showing, and puts the campaign map's scroll position back afterwards.
 */
export function useBattleMapSession() {
  const [choosingTile, setChoosingTile] = useState<BattleMapTile | null>(null);
  const [openTile, setOpenTile] = useState<BattleMapTile | null>(null);
  const [lastChoice, setLastChoice] = useState<BattleMapChoice | null>(null);

  const campaignGridRef = useRef<HTMLDivElement>(null);
  const { rememberScroll } = useMapScrollMemory(openTile != null, campaignGridRef);

  const viewBattleMap = (choice: BattleMapChoice) => {
    rememberScroll();
    setLastChoice(choice);
    setOpenTile(choosingTile);
    setChoosingTile(null);
  };

  const closeBattleMap = useCallback(() => {
    setChoosingTile(null);
    setOpenTile(null);
  }, []);

  return { choosingTile, setChoosingTile, openTile, lastChoice, setLastChoice, viewBattleMap, closeBattleMap, campaignGridRef };
}
