import type { BattleMapEntryRefusal } from "@/features/game/api/playerBattleMapApi";

import type { ResultingForce } from "../splitFormationsModel";
import { isClosedToAll, keepOpenPlacements, locationRefusals, placeForce, type Placements, type SplitGround } from "../splitLocations";

const BOG = "Horseman #2: Cannot enter bog.";

/** Stands at (4, 3), with East the only tile explored. */
function groundWithEast(entryRefusals: BattleMapEntryRefusal[], refusals: string[] = []): SplitGround {
  return { origin: { x: 4, y: 3 }, steps: [{ x: 5, y: 3, cost: null, isBlocked: entryRefusals.length > 0, refusals, entryRefusals }], tiles: [], biomes: [] };
}

function force(id: number, ...battleUnitIds: number[]): ResultingForce {
  return { id, pieces: battleUnitIds.map((unitInstanceId) => ({ id: unitInstanceId, unitInstanceId, size: 50, keepsOriginal: true })) };
}

describe("splitLocations", () => {
  it("closes a tile only to the units that cannot enter it", () => {
    const ground = groundWithEast([{ battleUnitId: 502, reason: BOG }]);

    expect(locationRefusals("East", [502], ground)).toEqual([BOG]);
    expect(locationRefusals("East", [501], ground)).toEqual([]);
    expect(isClosedToAll("East", [501, 502], ground)).toBe(false);
    expect(isClosedToAll("East", [502], ground)).toBe(true);
  });

  it("gives a reason shared by several units once", () => {
    const reason = "Another force is already on that tile.";
    const ground = groundWithEast([501, 502].map((battleUnitId) => ({ battleUnitId, reason })));

    expect(locationRefusals("East", [501, 502], ground)).toEqual([reason]);
  });

  it("closes a tile the player has not explored", () => {
    const ground = groundWithEast([]);

    expect(locationRefusals("North", [501], ground)).toEqual(["This tile has not been explored."]);
    expect(isClosedToAll("North", [501], ground)).toBe(true);
  });

  it("keeps a tile open when a step there would only lack the movement", () => {
    expect(locationRefusals("East", [501], groundWithEast([], ["Too little movement."]))).toEqual([]);
  });

  it("never closes the tile the Force stands on", () => {
    expect(locationRefusals("Current", [501, 502], groundWithEast([]))).toEqual([]);
  });

  it("gives each tile to one Force, and each Force one tile", () => {
    const placements: Placements = new Map([[1, "East"]]);

    expect(placeForce(placements, 2, "East")).toEqual(new Map([[2, "East"]]));
    expect(placeForce(placements, 1, "North")).toEqual(new Map([[1, "North"]]));
  });

  it("takes a Force off a tile it can no longer enter, and frees the tile of one that has gone", () => {
    const ground = groundWithEast([{ battleUnitId: 502, reason: BOG }]);
    const placements: Placements = new Map([
      [1, "East"],
      [2, "Current"],
    ]);

    expect(keepOpenPlacements(placements, [force(1, 501), force(2, 502)], ground)).toEqual(placements);
    expect(keepOpenPlacements(placements, [force(1, 501, 502)], ground)).toEqual(new Map());
  });
});
