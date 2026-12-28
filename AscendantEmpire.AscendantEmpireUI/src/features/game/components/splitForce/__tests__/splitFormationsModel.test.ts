import { createDivision, cutOut, joinForces, moveTo, pieceTroops, toBattleGroups, toSplitGroups, type Division, type SplitUnit } from "../splitFormationsModel";

const PLATOON: SplitUnit = { unitInstanceId: 1, joinsInAnyForce: false, size: 50, healthy: 50, injured: 0 };
const COMPANY: SplitUnit = { unitInstanceId: 2, joinsInAnyForce: false, size: 10, healthy: 10, injured: 0 };
const SETTLERS: SplitUnit = { unitInstanceId: 3, joinsInAnyForce: true, size: 100, healthy: 100, injured: 0 };

/** Each Force left to right, as its pieces: "1:40*" is 40 of Unit 1, keeping the original. */
function outline(division: Division): string[][] {
  return division.forces.map(({ pieces }) => pieces.map(({ unitInstanceId, size, keepsOriginal }) => `${unitInstanceId}:${size}${keepsOriginal ? "*" : ""}`));
}

/** The piece at a place in a Force, both counted from 0. */
function pieceId(division: Division, force: number, piece = 0): number {
  return division.forces[force].pieces[piece].id;
}

function forceId(division: Division, force: number): number {
  return division.forces[force].id;
}

describe("a division for a battle", () => {
  const PLATOON_IN_BATTLE: SplitUnit = { ...PLATOON, joinsInAnyForce: true };

  it("opens a Unit already divided for a battle in the groups it is in", () => {
    const division = createDivision(
      [PLATOON_IN_BATTLE, { ...COMPANY, joinsInAnyForce: true }],
      [
        { unitInstanceId: 1, size: 30, battleGroupNumber: null },
        { unitInstanceId: 1, size: 20, battleGroupNumber: 1 },
        { unitInstanceId: 2, size: 10, battleGroupNumber: 1 },
      ],
    );

    expect(toBattleGroups(division)).toEqual([
      { pieces: [{ unitInstanceId: 1, size: 30 }] },
      {
        pieces: [
          { unitInstanceId: 1, size: 20 },
          { unitInstanceId: 2, size: 10 },
        ],
      },
    ]);
  });

  it("joins two formations of a Unit that share a battle group", () => {
    const start = createDivision([PLATOON_IN_BATTLE], [{ unitInstanceId: 1, size: 50, battleGroupNumber: null }]);
    const once = cutOut(start, pieceId(start, 0), 10);
    const twice = cutOut(once, pieceId(once, 0), 10);

    expect(outline(joinForces(twice, forceId(twice, 1), forceId(twice, 2)))).toEqual([["1:30"], ["1:20"]]);
  });
});

describe("cutOut", () => {
  it("cuts a formation into a new Force to the right, leaving the rest with the original", () => {
    const start = createDivision([PLATOON]);

    expect(outline(cutOut(start, pieceId(start, 0), 10))).toEqual([["1:40*"], ["1:10"]]);
  });

  it("puts the new Force directly beside the one it came from", () => {
    const start = createDivision([PLATOON, COMPANY]);
    const apart = cutOut(start, pieceId(start, 0, 1), 10);

    expect(outline(cutOut(apart, pieceId(apart, 0), 20))).toEqual([["1:30*"], ["1:20"], ["2:10*"]]);
  });

  it("moves a whole Unit without cutting it", () => {
    const start = createDivision([PLATOON, COMPANY]);

    expect(outline(cutOut(start, pieceId(start, 0, 0), 50))).toEqual([["2:10*"], ["1:50*"]]);
  });

  it("changes nothing when the piece is already a Force by itself", () => {
    const start = createDivision([PLATOON]);

    expect(cutOut(start, pieceId(start, 0), 50)).toBe(start);
  });
});

describe("moveTo", () => {
  const platoonCut = (() => {
    const start = createDivision([PLATOON, COMPANY]);

    return cutOut(start, pieceId(start, 0), 10);
  })();

  it("rejoins a formation to the Unit it was cut from", () => {
    expect(outline(moveTo(platoonCut, pieceId(platoonCut, 1), 10, forceId(platoonCut, 0)))).toEqual([["1:50*", "2:10*"]]);
  });

  /** They have no commander over both, so they are two Units until they are back with the original. */
  it("keeps two formations of one Unit apart in a Force without the original", () => {
    expect(outline(moveTo(platoonCut, pieceId(platoonCut, 0), 10, forceId(platoonCut, 1)))).toEqual([["1:30*", "2:10*"], ["1:10", "1:10"]]);
  });

  it("gathers the formations when the original joins them", () => {
    const three = moveTo(platoonCut, pieceId(platoonCut, 0), 10, forceId(platoonCut, 1));

    expect(outline(moveTo(three, pieceId(three, 0), 30, forceId(three, 1)))).toEqual([["2:10*"], ["1:50*"]]);
  });

  it("joins an unled Unit's groups in any Force, keeping the original if either did", () => {
    const start = createDivision([SETTLERS, COMPANY]);
    const once = cutOut(start, pieceId(start, 0), 25);
    const twice = moveTo(once, pieceId(once, 0), 25, forceId(once, 1));

    expect(outline(twice)).toEqual([["3:50*", "2:10*"], ["3:50"]]);
    expect(outline(moveTo(twice, pieceId(twice, 0), 50, forceId(twice, 1)))).toEqual([["2:10*"], ["3:100*"]]);
  });

  it("removes a Force when its last piece leaves, and leaves the target in its place", () => {
    const start = createDivision([PLATOON, COMPANY]);
    const apart = cutOut(start, pieceId(start, 0, 1), 10);

    expect(outline(moveTo(apart, pieceId(apart, 0), 50, forceId(apart, 1)))).toEqual([["2:10*", "1:50*"]]);
  });

  it("changes nothing when a piece is dropped on its own Force", () => {
    expect(moveTo(platoonCut, pieceId(platoonCut, 0), 10, forceId(platoonCut, 0))).toBe(platoonCut);
  });
});

describe("joinForces", () => {
  it("keeps the earlier Force's place and rejoins its pieces", () => {
    const start = createDivision([PLATOON, COMPANY]);
    const once = cutOut(start, pieceId(start, 0), 10);
    const twice = cutOut(once, pieceId(once, 0, 1), 10);

    expect(outline(twice)).toEqual([["1:40*"], ["2:10*"], ["1:10"]]);

    const joined = joinForces(twice, forceId(twice, 2), forceId(twice, 0));

    expect(outline(joined)).toEqual([["1:50*"], ["2:10*"]]);
    expect(forceId(joined, 0)).toBe(forceId(twice, 0));
  });
});

describe("pieceTroops", () => {
  /** The same case as the server's UnitDivisionRulesTests, since the preview has to match what the server does. */
  it("shares a mauled Unit's troops as the server does, never with more wounded than troops", () => {
    const start = createDivision([{ ...PLATOON, size: 140, healthy: 1, injured: 10 }]);
    const once = cutOut(start, pieceId(start, 0), 60);
    const division = cutOut(once, pieceId(once, 0), 20);

    expect(outline(division)).toEqual([["1:60*"], ["1:20"], ["1:60"]]);
    // Shared by size, the piece of 20 would have two wounded and only one troop.
    expect(division.forces.map((_force, index) => pieceTroops(division).get(pieceId(division, index)))).toEqual([
      { troops: 5, injured: 5 },
      { troops: 1, injured: 1 },
      { troops: 5, injured: 4 },
    ]);
  });

  it("shares troops by size", () => {
    const start = createDivision([{ ...PLATOON, healthy: 35, injured: 5 }]);
    const division = cutOut(start, pieceId(start, 0), 10);

    expect(division.forces.map((_force, index) => pieceTroops(division).get(pieceId(division, index)))).toEqual([
      { troops: 32, injured: 4 },
      { troops: 8, injured: 1 },
    ]);
  });
});

describe("toSplitGroups", () => {
  it("lists the Forces left to right, as the server takes them", () => {
    const start = createDivision([PLATOON, COMPANY]);

    expect(toSplitGroups(cutOut(start, pieceId(start, 0), 10))).toEqual([
      {
        pieces: [
          { unitInstanceId: 1, size: 40, keepsOriginal: true },
          { unitInstanceId: 2, size: 10, keepsOriginal: true },
        ],
      },
      { pieces: [{ unitInstanceId: 1, size: 10, keepsOriginal: false }] },
    ]);
  });
});
