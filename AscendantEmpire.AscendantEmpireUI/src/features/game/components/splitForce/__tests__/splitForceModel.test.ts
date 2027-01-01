import { apportionByLargestRemainder, buildSplitAtoms } from "../splitForceModel";

describe("buildSplitAtoms", () => {
  it.each([10, 25].flatMap((baseSize) => [1, 2, 7].flatMap((groups) => [0, 1, baseSize - 1].map((leftover) => ({ baseSize, groups, leftover })))))(
    "makes $groups groups of $baseSize, with the $leftover left over on the last",
    ({ baseSize, groups, leftover }) => {
      const atoms = buildSplitAtoms(groups * baseSize + leftover, baseSize);

      expect(atoms).toHaveLength(groups);
      expect(atoms.slice(0, -1).every((size) => size === baseSize)).toBe(true);
      expect(atoms.at(-1)).toBe(baseSize + leftover);
    },
  );

  it("yields no groups for a force smaller than one", () => {
    expect(buildSplitAtoms(24, 25)).toEqual([]);
  });

  it("yields no groups when the organisation has no base size, rather than dividing by zero", () => {
    expect(buildSplitAtoms(200, 0)).toEqual([]);
  });
});

describe("apportionByLargestRemainder", () => {
  it.each([[[1, 1, 1]], [[25, 75, 100]], [[60, 60, 20]]])("shares any total between %j without creating or losing any", (weights) => {
    const weightSum = weights.reduce((sum, weight) => sum + weight, 0);

    for (let total = 0; total <= weightSum; total++) {
      const parts = apportionByLargestRemainder(weights, total);

      expect(parts.reduce((sum, part) => sum + part, 0)).toBe(total);
      parts.forEach((part, index) => expect(Math.abs(part - (total * weights[index]) / weightSum)).toBeLessThan(1));
    }
  });

  it("gives a tied leftover to the earlier part, as the server does", () => {
    expect(apportionByLargestRemainder([1, 1, 1], 10)).toEqual([4, 3, 3]);
  });
});
