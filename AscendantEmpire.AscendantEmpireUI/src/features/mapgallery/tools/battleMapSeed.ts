const MIN_SEED = -(2n ** 63n);
const MAX_SEED = 2n ** 63n - 1n;

const RANDOM_SEED_LIMIT = 1_000_000_000;

/** The message to show, or null when the text is a whole number a 64-bit integer can hold. */
export function seedError(text: string): string | null {
  const trimmed = text.trim();

  if (trimmed === "") {
    return "Enter a seed.";
  }

  if (!/^-?\d+$/.test(trimmed)) {
    return "Seed must be a whole number.";
  }

  const seed = BigInt(trimmed);

  return seed < MIN_SEED || seed > MAX_SEED ? "Seed is too large." : null;
}

/** Kept short enough to read out or retype. */
export function randomSeed(): string {
  return String(Math.floor(Math.random() * RANDOM_SEED_LIMIT));
}
