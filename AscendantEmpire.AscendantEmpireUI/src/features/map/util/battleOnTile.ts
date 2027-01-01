import type { TileCell } from "@/features/map/components/TileTypes";

/** Whether a battle is being fought on the tile, whoever is fighting it. The API reports such a tile as Disputed for as long as the battle lasts. */
export function hasBattleOnTile(tile: TileCell): boolean {
  return tile.ownership?.status === "Disputed";
}

/**
 * One of the player's own units in the battle on the tile, or null when they are not part of it.
 *
 * A battle takes in every force on its tile and nothing may step onto it afterwards, so a unit standing there is a unit fighting there.
 */
export function ownUnitInBattleOnTile(tile: TileCell, playerId: number | null | undefined): number | null {
  if (playerId == null || !hasBattleOnTile(tile)) {
    return null;
  }

  return tile.forces?.find((force) => force.ownerPlayerId === playerId)?.id ?? null;
}
