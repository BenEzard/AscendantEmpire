import type { ObservedStructureTile, TileCell } from "@/features/map/components/TileTypes";
import { hasBattleOnTile, ownUnitInBattleOnTile } from "@/features/map/util/battleOnTile";
import { ownedSettlementOnTile } from "./ownedSettlementOnTile";

export type TileDoubleClickTarget =
  | { kind: "battle"; unitId: number }
  | { kind: "othersBattle" }
  | { kind: "settlement"; settlement: ObservedStructureTile }
  | { kind: "nothing" };

/** What double clicking a watched tile opens. A battle comes before a settlement on the same tile. */
export function tileDoubleClickTarget(tile: TileCell, playerId: number | null | undefined): TileDoubleClickTarget {
  if (hasBattleOnTile(tile)) {
    const unitId = ownUnitInBattleOnTile(tile, playerId);

    return unitId == null ? { kind: "othersBattle" } : { kind: "battle", unitId };
  }

  const settlement = ownedSettlementOnTile(tile, playerId);

  return settlement == null ? { kind: "nothing" } : { kind: "settlement", settlement };
}
