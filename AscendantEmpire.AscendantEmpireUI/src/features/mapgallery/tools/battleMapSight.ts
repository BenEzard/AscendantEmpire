/** Matches the server's limit. */
export const MAXIMUM_SIGHT = 1_000;

/** The Sight typed into the toolbar, or null when it is not one the server accepts. */
export function parseSight(text: string): number | null {
  const sight = text.trim() === "" ? NaN : Number(text);

  return sight >= 0 && sight <= MAXIMUM_SIGHT ? sight : null;
}
