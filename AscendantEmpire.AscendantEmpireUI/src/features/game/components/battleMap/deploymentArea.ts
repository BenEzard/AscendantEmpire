import { BATTLE_MAP_BORDER_TILES } from "@/components/map/battleMapBorder";
import type { BattleDeploymentArea } from "@/features/game/api/playerBattleMapApi";

/** A block of battle map tiles, both ends included. */
export interface TileBlock {
  left: number;
  top: number;
  right: number;
  bottom: number;
}

/** The tiles a Force can be deployed on. Matches `BattleDeploymentAreaRules.Contains` on the server. */
export function deploymentAreaTiles(area: BattleDeploymentArea, mapSize: number): TileBlock {
  const first = BATTLE_MAP_BORDER_TILES;
  const last = mapSize - 1 - first;
  const centreFirst = Math.floor(mapSize / 3);
  const centreLast = mapSize - 1 - centreFirst;

  switch (area) {
    case "North":
      return { left: first, top: first, right: last, bottom: first };
    case "East":
      return { left: last, top: first, right: last, bottom: last };
    case "South":
      return { left: first, top: last, right: last, bottom: last };
    case "West":
      return { left: first, top: first, right: first, bottom: last };
    case "Centre":
      return { left: centreFirst, top: centreFirst, right: centreLast, bottom: centreLast };
  }
}
