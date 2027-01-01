import { isInForceOfSeveralUnits, nameOfGroup, type OwnBattlePiece } from "../battleForces";

const UNIT_NAMES = new Map([[5, "Spearman"]]);

const piece = (unitInstanceId: number, battleGroupNumber: number | null = null, commandId = 9, unitTemplateId = 5): OwnBattlePiece => ({
  unitInstanceId,
  commandId,
  battleGroupNumber,
  unitTemplateId,
  forceName: "Vanguard",
});

const OTHER_FORCES = [piece(90, 1, 7), piece(91, 2, 8)];

describe("nameOfGroup", () => {
  it.each([
    { group: "a whole Force of one Unit", pieces: [piece(1)], others: [], name: "Vanguard" },
    { group: "a whole Force of several Units", pieces: [piece(1), piece(2)], others: [], name: "Vanguard" },
    { group: "one Unit of a divided Force", pieces: [piece(1)], others: [piece(2, 1)], name: "Spearman" },
    { group: "several Units of one type in a divided Force", pieces: [piece(1), piece(2)], others: [piece(3, 1)], name: "Spearman" },
    { group: "Units of several types in a divided Force", pieces: [piece(1), piece(2, null, 9, 6)], others: [piece(3, 1)], name: "Vanguard" },
    { group: "several pieces of one Unit in a divided Force", pieces: [piece(1), piece(1)], others: [piece(2, 1)], name: "Spearman" },
  ])("calls $group $name, whatever other Forces are in the battle", ({ pieces, others, name }) => {
    expect(nameOfGroup(pieces, [...OTHER_FORCES, ...pieces, ...others], UNIT_NAMES)).toBe(name);
  });
});

describe("isInForceOfSeveralUnits", () => {
  it.each([
    { force: "a Command of one Unit", unit: piece(1), others: [], expected: false },
    { force: "a Command of one divided Unit", unit: piece(1), others: [piece(1, 1)], expected: false },
    { force: "a Command of several Units", unit: piece(1), others: [piece(2)], expected: true },
    { force: "the one Unit split off a Command of several", unit: piece(1, 1), others: [piece(2)], expected: true },
  ])("is $expected for $force", ({ unit, others, expected }) => {
    expect(isInForceOfSeveralUnits(unit, [...OTHER_FORCES, unit, ...others])).toBe(expected);
  });
});
