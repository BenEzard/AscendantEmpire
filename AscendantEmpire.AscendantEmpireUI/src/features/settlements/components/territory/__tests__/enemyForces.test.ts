import type { CampaignMapTileDto, ObservedForceDto } from "@/features/map/api/playerCampaignMapApi";

import { enemyForcesByTileKey } from "../enemyForces";

function force(id: number, ownerPlayerId: number): ObservedForceDto {
  return { id, ownerPlayerId, unitTemplateId: 5, healthyTroops: 10, injuredTroops: 0, initialStrength: 10 } as ObservedForceDto;
}

function mapTile(x: number, forces: ObservedForceDto[]): CampaignMapTileDto {
  return { xCoord: x, yCoord: 10, forces } as unknown as CampaignMapTileDto;
}

describe("enemyForcesByTileKey", () => {
  /** The player's own forces say nothing about who is on their ground; a tile they share with an enemy is still the enemy's to report. */
  it("keys other players' forces by tile, passing over the player's own", () => {
    const byTileKey = enemyForcesByTileKey([mapTile(10, [force(1, 3)]), mapTile(11, [force(2, 2)]), mapTile(12, [force(3, 2), force(4, 3)]), mapTile(13, [])], 2);

    expect([...byTileKey.entries()].map(([key, enemy]) => [key, enemy.id])).toEqual([
      ["10,10", 1],
      ["12,10", 4],
    ]);
  });
});
