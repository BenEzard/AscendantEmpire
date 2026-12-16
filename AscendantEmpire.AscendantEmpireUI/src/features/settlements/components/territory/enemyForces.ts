import type { CampaignMapTileDto, ObservedForceDto } from "@/features/map/api/playerCampaignMapApi";

/**
 * The first of other players' forces on each tile the campaign map can see right now, by its `"x,y"`.
 *
 * Read off the map's live tiles rather than the intelligence log, so it carries the strength the map's health bar draws and never a force last seen there long ago.
 */
export function enemyForcesByTileKey(mapTiles: readonly CampaignMapTileDto[], playerId: number | null): Map<string, ObservedForceDto> {
  const byTileKey = new Map<string, ObservedForceDto>();

  for (const tile of mapTiles) {
    const enemy = tile.forces?.find((force) => force.ownerPlayerId !== playerId);

    if (enemy != null) {
      byTileKey.set(`${tile.xCoord},${tile.yCoord}`, enemy);
    }
  }

  return byTileKey;
}
