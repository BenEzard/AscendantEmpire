/** What somebody the player has not met is called, matching the server's `UnknownPeople.DISPLAY_NAME`. */
export const UNKNOWN_PEOPLE_NAME = "An Unknown People";

/**
 * A people's faction name, or the same words for everybody the player has not met.
 *
 * The players list leaves unmet players out, so a missing id means exactly that. Never fall back to the id: it would tell one stranger from another.
 */
export function nameOfPeople(playerId: number, factionNameByPlayerId: ReadonlyMap<number, string> | undefined): string {
  return factionNameByPlayerId?.get(playerId) ?? UNKNOWN_PEOPLE_NAME;
}
