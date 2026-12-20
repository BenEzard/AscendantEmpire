import { gamePlayersKey } from "@/features/game/hooks/useGamePlayers";
import { nameOfPeople } from "@/features/game/unknownPeople";
import { describeTileOwnership, type TileOwnership } from "@/types/map/Ownership";

const FACTION_NAMES = new Map([[1, "Rome"]]);

function ownership(overrides: Partial<TileOwnership>): TileOwnership {
  return {
    status: "Owned",
    ownedByPlayerId: null,
    occupiedByPlayerId: null,
    lastOwnedByPlayerId: null,
    effectiveHolderPlayerId: null,
    claimedByPlayerIds: [],
    isRebelling: false,
    ...overrides,
  };
}

describe("nameOfPeople", () => {
  it("names a people the player has met by their faction", () => {
    expect(nameOfPeople(1, FACTION_NAMES)).toBe("Rome");
  });

  it("gives an unknown people no number, since a number would tell one stranger from another", () => {
    expect(nameOfPeople(7, FACTION_NAMES)).toBe("An Unknown People");
  });

  it("reads as unknown while the players list is missing", () => {
    expect(nameOfPeople(1, undefined)).toBe("An Unknown People");
  });
});

describe("describeTileOwnership for peoples not met", () => {
  it("says the ground is owned without saying by whom", () => {
    expect(describeTileOwnership(ownership({ ownedByPlayerId: 7, effectiveHolderPlayerId: 7 }), FACTION_NAMES)).toBe("Owned by An Unknown People");
  });

  it("names several unknown claimants once, since listing each would count them", () => {
    expect(describeTileOwnership(ownership({ status: "Claimed", claimedByPlayerIds: [1, 7, 8] }), FACTION_NAMES)).toBe("Claimed by Rome, An Unknown People");
  });
});

describe("gamePlayersKey", () => {
  it("differs between two players of one game, who have not met the same peoples", () => {
    expect(gamePlayersKey(1, 10)).not.toEqual(gamePlayersKey(1, 11));
  });
});
