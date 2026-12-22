import { useCallback, useState, type RefObject } from "react";
import { useMapScrollMemory } from "@/hooks/useMapScrollMemory";

/** The battle map being shown: its campaign tile, and the Unit it was opened from, or null when it was opened from the tile. */
export interface OpenBattleMap {
  x: number;
  y: number;
  unitId: number | null;
}

/** Owns which battle map is shown in place of the campaign map, and puts the campaign map's scroll position back afterwards. */
export function useBattleMapView(gameId: number | undefined, gridRef: RefObject<HTMLDivElement | null>) {
  const [battleMap, setBattleMap] = useState<OpenBattleMap | null>(null);
  const [isCheckingVision, setIsCheckingVision] = useState(false);

  // A tile of one game means nothing in the next.
  const [seenGameId, setSeenGameId] = useState(gameId);
  if (gameId !== seenGameId) {
    setSeenGameId(gameId);
    setBattleMap(null);
    setIsCheckingVision(false);
  }

  const { rememberScroll } = useMapScrollMemory(battleMap != null, gridRef);

  const openBattleMap = useCallback(
    (map: OpenBattleMap) => {
      rememberScroll();
      setBattleMap(map);
    },
    [rememberScroll],
  );

  const closeBattleMap = useCallback(() => {
    setBattleMap(null);
    setIsCheckingVision(false);
  }, []);

  const toggleCheckVision = useCallback(() => setIsCheckingVision((checking) => !checking), []);

  return { battleMap, openBattleMap, closeBattleMap, isCheckingVision, toggleCheckVision };
}
