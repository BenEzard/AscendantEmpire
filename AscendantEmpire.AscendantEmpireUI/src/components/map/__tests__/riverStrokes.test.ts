import { describe, expect, it } from "vitest";
import { canonicalRiverEdgeId, riverEdgePath } from "../riverStrokes";

/** The numbers in a path's `d`, in order. */
function pathNumbers(d: string): number[] {
  return d.match(/-?\d+(\.\d+)?/g)!.map(Number);
}

describe("canonicalRiverEdgeId", () => {
  it("names an edge the same from either tile, so fog revealing the owner does not reshape the river", () => {
    expect(canonicalRiverEdgeId(3, 4, "north")).toBe(canonicalRiverEdgeId(3, 3, "south"));
    expect(canonicalRiverEdgeId(3, 4, "west")).toBe(canonicalRiverEdgeId(2, 4, "east"));
  });
});

describe("riverEdgePath", () => {
  it("draws the same curve for the same edge every time, so a river looks the same on every load", () => {
    expect(riverEdgePath("2,5,south", 100, 300, 150, 300)).toBe(riverEdgePath("2,5,south", 100, 300, 150, 300));
  });

  it("starts and ends exactly on the edge's corners, so neighbouring edges join", () => {
    const numbers = pathNumbers(riverEdgePath("2,5,east", 150, 250, 150, 300));

    expect(numbers.slice(0, 2)).toEqual([150, 250]);
    expect(numbers.slice(-2)).toEqual([150, 300]);
  });

  it("bows off the boundary but stays close to it, so the river still reads as lying between two tiles", () => {
    // A horizontal edge 50px long: every y on the curve should sit within a few pixels of 300, and not all of them on it.
    const yValues = pathNumbers(riverEdgePath("2,5,south", 100, 300, 150, 300)).filter((_, index) => index % 2 === 1);

    expect(yValues.some((y) => y !== 300)).toBe(true);
    expect(yValues.every((y) => Math.abs(y - 300) <= 50 * 0.14)).toBe(true);
  });

  it("varies the curve between edges, so a run of river meanders rather than repeating one shape", () => {
    const shapes = new Set(Array.from({ length: 10 }, (_, x) => riverEdgePath(`${x},0,south`, 0, 50, 50, 50)));

    expect(shapes.size).toBeGreaterThan(1);
  });
});
