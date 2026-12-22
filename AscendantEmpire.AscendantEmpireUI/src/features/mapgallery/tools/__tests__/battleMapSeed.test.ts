// The seed rules: what counts as a seed the server can take, without ever rounding one through a JavaScript number.

import { randomSeed, seedError } from "../battleMapSeed";

describe("seedError", () => {
  it.each(["", "  "])("asks for a seed when given %j", (text) => {
    expect(seedError(text)).toBe("Enter a seed.");
  });

  it.each(["1.5", "abc", "1e5"])("refuses %j, which is not a whole number", (text) => {
    expect(seedError(text)).toBe("Seed must be a whole number.");
  });

  it.each(["9223372036854775808", "-9223372036854775809"])("refuses %s, which a 64-bit integer cannot hold", (text) => {
    expect(seedError(text)).toBe("Seed is too large.");
  });

  it.each(["9223372036854775807", "-5", "0", " 42 "])("accepts %j", (text) => {
    expect(seedError(text)).toBeNull();
  });
});

describe("randomSeed", () => {
  it("is always a seed the server can take", () => {
    for (let attempt = 0; attempt < 100; attempt++) {
      expect(seedError(randomSeed())).toBeNull();
    }
  });
});
