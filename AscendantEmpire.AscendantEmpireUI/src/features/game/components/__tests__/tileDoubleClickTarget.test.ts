import type { ObservedForceTile, ObservedStructureTile, TileCell } from "@/features/map/components/TileTypes";
import type { TileOwnershipStatus } from "@/types/map/Ownership";
import { tileDoubleClickTarget } from "../tileDoubleClickTarget";

const PLAYER_ID = 1;
const RIVAL_ID = 2;
const OTHER_RIVAL_ID = 3;

const SETTLEMENT = { id: 7, settlementName: "Ravenhold", completionPercent: 100 } as ObservedStructureTile;

function tile(status: TileOwnershipStatus, forceOwnerIds: number[], hasOwnSettlement: boolean): TileCell {
  return {
    x: 3,
    y: 4,
    biomeTypeId: "Grassland",
    geographyTypeId: "Flat",
    isExplored: true,
    structures: hasOwnSettlement ? [SETTLEMENT] : [],
    forces: forceOwnerIds.map((ownerPlayerId) => ({ id: ownerPlayerId * 10, ownerPlayerId }) as ObservedForceTile),
    ownership: {
      status,
      ownedByPlayerId: hasOwnSettlement ? PLAYER_ID : null,
      occupiedByPlayerId: null,
      lastOwnedByPlayerId: null,
      effectiveHolderPlayerId: hasOwnSettlement ? PLAYER_ID : null,
      claimedByPlayerIds: [],
      isRebelling: false,
    },
  };
}

describe("tileDoubleClickTarget", () => {
  describe.each([true, false])("with the player's own settlement there: %s", (hasOwnSettlement) => {
    it("opens a battle the player is fighting, from their own unit", () => {
      expect(tileDoubleClickTarget(tile("Disputed", [RIVAL_ID, PLAYER_ID], hasOwnSettlement), PLAYER_ID)).toEqual({ kind: "battle", unitId: PLAYER_ID * 10 });
    });

    /** The forces may not be visible either, when the player has not spotted them. */
    it.each([[[RIVAL_ID, OTHER_RIVAL_ID]], [[]]])("reports a battle between others, seeing the forces of players %j", (forceOwnerIds) => {
      expect(tileDoubleClickTarget(tile("Disputed", forceOwnerIds, hasOwnSettlement), PLAYER_ID)).toEqual({ kind: "othersBattle" });
    });

    it("leaves a tile with no battle to its settlement, whoever stands there", () => {
      const target = tileDoubleClickTarget(tile("Owned", [PLAYER_ID, RIVAL_ID], hasOwnSettlement), PLAYER_ID);

      expect(target).toEqual(hasOwnSettlement ? { kind: "settlement", settlement: SETTLEMENT } : { kind: "nothing" });
    });
  });
});
