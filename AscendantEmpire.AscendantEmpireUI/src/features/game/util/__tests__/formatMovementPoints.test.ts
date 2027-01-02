import { formatMovementPoints } from "../formatMovementPoints";

describe("formatMovementPoints", () => {
  it.each([
    [2, "2"],
    [1.5, "1.5"],
    [0.75, "0.75"],
    [5 - 4.9, "0.1"],
    [-0.25, "-0.25"],
  ])("shows %s as %s, with no more decimals than it needs", (points, expected) => {
    expect(formatMovementPoints(points)).toBe(expected);
  });
});
