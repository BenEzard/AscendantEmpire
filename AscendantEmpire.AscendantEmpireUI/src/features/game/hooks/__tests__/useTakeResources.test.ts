import type { TakeResourcesResult } from "../../api/takeResourcesApi";
import { describeTake } from "../useTakeResources";

function line(assetId: number, assetDisplayName: string, amount: number) {
  return { assetId, assetDisplayName, amount };
}

function result(overrides: Partial<TakeResourcesResult> = {}): TakeResourcesResult {
  return { xCoord: 1, yCoord: 1, forces: [], resources: [], discarded: [], ...overrides };
}

describe("describeTake", () => {
  /** The player cares what is in the holds, not how many units of a patch that cost — so the haul is read out in assets. */
  it("pools what every force gained into one haul", () => {
    const message = describeTake(
      result({
        forces: [
          { unitInstanceId: 4, displayName: "Settler", spentTurn: true, gained: [line(7, "Berries", 20)], gaveAway: [], shortfall: [] },
          { unitInstanceId: 9, displayName: "Scout", spentTurn: true, gained: [line(7, "Berries", 10), line(8, "Fish", 5)], gaveAway: [], shortfall: [] },
        ],
      }),
    );

    expect(message).toBe("Loaded 30 Berries, 5 Fish.");
  });

  /** The quantities the player dragged against were their own estimates, so a plan the patch could not meet has to say so. */
  it("says what the tile could not supply", () => {
    const message = describeTake(
      result({
        forces: [{ unitInstanceId: 4, displayName: "Settler", spentTurn: true, gained: [line(7, "Berries", 20)], gaveAway: [], shortfall: [line(7, "Berries", 5)] }],
      }),
    );

    expect(message).toBe("Loaded 20 Berries. There was not enough for 5 Berries.");
  });

  /** Goods a force gives up that nobody takes are destroyed until dropping is built, which is not something to pass over in silence. */
  it("reports what was discarded", () => {
    const message = describeTake(result({ discarded: [line(8, "Rocks", 3)] }));

    expect(message).toBe("Nothing was loaded. Discarded 3 Rocks.");
  });

  it("names an emptied resource, since its button will be gone on the next look", () => {
    const message = describeTake(
      result({
        forces: [{ unitInstanceId: 4, displayName: "Settler", spentTurn: true, gained: [line(7, "Berries", 20)], gaveAway: [], shortfall: [] }],
        resources: [
          { mapResourceInstanceId: 41, displayName: "Berry Patch", unitsTaken: 20, isExhausted: true },
          { mapResourceInstanceId: 42, displayName: "Fishery", unitsTaken: 3, isExhausted: false },
        ],
      }),
    );

    expect(message).toBe("Loaded 20 Berries. The Berry Patch is now exhausted.");
  });
});
