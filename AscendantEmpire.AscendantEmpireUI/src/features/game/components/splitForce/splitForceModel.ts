// How an unled Unit breaks into base groups, and how troops are shared between parts. The rules mirror UnledSplitRules on the server.

/**
 * The sizes of the smallest groups an unled Unit can be cut into.
 *
 * Troops that don't fill a group ride on the last one, so 190 in groups of 25 is seven groups, the last of 40. Empty when there are too few for one group.
 */
export function buildSplitAtoms(totalStrength: number, baseSize: number): number[] {
  if (baseSize <= 0 || totalStrength < baseSize) {
    return [];
  }

  const atomCount = Math.floor(totalStrength / baseSize);
  const remainder = totalStrength - atomCount * baseSize;

  return Array.from({ length: atomCount }, (_unused, index) => (index === atomCount - 1 ? baseSize + remainder : baseSize));
}

/**
 * Divides `total` between the given weights so the parts are whole numbers that sum back to `total` exactly.
 *
 * Each part gets its exact share rounded down, and the units left over by that rounding go to the parts with
 * the largest discarded fractions — the standard largest-remainder apportionment. Ties fall to the earlier
 * part, so the result is deterministic and doesn't shuffle as the player cuts.
 */
export function apportionByLargestRemainder(weights: readonly number[], total: number): number[] {
  const weightSum = weights.reduce((runningTotal, weight) => runningTotal + weight, 0);

  if (weights.length === 0 || weightSum <= 0 || total <= 0) {
    return weights.map(() => 0);
  }

  const exactShares = weights.map((weight) => (total * weight) / weightSum);
  const parts = exactShares.map((share) => Math.floor(share));

  // What rounding down threw away, handed out one unit at a time to whoever lost the most to it.
  let unitsToDistribute = total - parts.reduce((runningTotal, part) => runningTotal + part, 0);

  const byDiscardedFraction = exactShares
    .map((share, index) => ({ index, fraction: share - Math.floor(share) }))
    .sort((left, right) => right.fraction - left.fraction || left.index - right.index);

  for (const candidate of byDiscardedFraction) {
    if (unitsToDistribute <= 0) {
      break;
    }

    parts[candidate.index]++;
    unitsToDistribute--;
  }

  return parts;
}
