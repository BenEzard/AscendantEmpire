/** Which Battle Map to generate for a campaign tile. */
export interface BattleMapChoice {
  /** Text, because a JavaScript number cannot hold every 64-bit seed exactly. */
  seed: string;
  size: number;
}

/** The campaign tile a Battle Map is for, with its terrain in words. */
export interface BattleMapTile {
  x: number;
  y: number;
  description: string;
}
