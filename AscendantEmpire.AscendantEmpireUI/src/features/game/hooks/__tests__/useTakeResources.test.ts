import type { TakeResourcesResult } from "../../api/takeResourcesApi";
import { describeTake } from "../useTakeResources";

function line(assetId: number, assetDisplayName: string, amount: number) {
  return { assetId, assetDisplayName, amount };
}

function result(overrides: Partial<TakeResourcesResult> = {}): TakeResourcesResult {
  return { xCoord: 1, yCoord: 1, forces: [], resources: [], dropped: [], banked: [], returned: [], ...overrides };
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

  /** A pile is something anyone can pick up, so the player is told where their goods were left. */
  it("reports what was left on the tile", () => {
    const message = describeTake(result({ dropped: [line(8, "Rocks", 3)] }));

    expect(message).toBe("Nothing was loaded. Left 3 Rocks on the tile.");
  });

  it("reports what went into the settlement's stores", () => {
    const message = describeTake(result({ banked: [line(8, "Rocks", 3)] }));

    expect(message).toBe("Nothing was loaded. Stored 3 Rocks in your settlement.");
  });

  it("reports what went back into the land", () => {
    const message = describeTake(result({ returned: [line(7, "Berries", 4)] }));

    expect(message).toBe("Nothing was loaded. Returned 4 Berries to the land.");
  });

  it("reports a drop that went three ways in pile, store, land order", () => {
    const message = describeTake(result({ dropped: [line(8, "Rocks", 1)], banked: [line(9, "Wood", 2)], returned: [line(7, "Berries", 3)] }));

    expect(message).toBe("Nothing was loaded. Left 1 Rocks on the tile. Stored 2 Wood in your settlement. Returned 3 Berries to the land.");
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
