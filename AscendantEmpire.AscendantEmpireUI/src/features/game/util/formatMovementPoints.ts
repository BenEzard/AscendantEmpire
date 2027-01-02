/**
 * Formats a movement-point value for display with up to two decimal places, dropping trailing zeros.
 */
export function formatMovementPoints(points: number): string {
  return String(Number(points.toFixed(2)));
}
