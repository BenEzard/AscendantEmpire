import { http } from "@/api/http";

/**
 * What a notification is about.
 *
 * The `PlayerNotificationType` enum's member names — the API serialises enums as strings. Also the key a later per-player opt-out will filter on.
 */
export type PlayerNotificationType =
  | "TechnologiesAvailable"
  | "TechnologyDiscovered"
  | "SettlementConstructionAbandoned"
  | "UnitComponentUnlocked"
  | "UnitTemplateUnlocked"
  | "FirstContact";

/** The area a notification belongs to, which decides the group it appears in. The `InformationCategory` enum's member names. */
export type InformationCategory = "Military" | "Technology" | "Diplomacy" | "DomesticManagement";

/**
 * One line of the player's digest, composed by the server.
 *
 * Unlike a sighting report, the sentence arrives finished: a notification's wording is fixed and its names come from a catalogue, so there is nothing to phrase
 * here. What this side decides is which group the line goes in.
 */
export interface PlayerNotification {
  notificationType: PlayerNotificationType;
  category: InformationCategory;
  message: string;
  /** Where clicking the line pans to, or null when it goes nowhere. Null on every notification the server raises today. */
  xCoord: number | null;
  yCoord: number | null;
  /** The player the line is about, whose introduction clicking it opens, or null when it is not about one. */
  subjectPlayerId: number | null;
}

type PlayerNotificationWireDto = Partial<PlayerNotification>;

type PlayerNotificationFeedWireDto = Partial<{ notifications: PlayerNotificationWireDto[] }>;

/** Drops anything the server could not have meant — a line with no message says nothing, and a line with no type cannot be grouped or filtered. */
function normalizePlayerNotification(wire: PlayerNotificationWireDto): PlayerNotification | null {
  if (wire.notificationType == null || wire.category == null || wire.message == null) {
    return null;
  }

  return {
    notificationType: wire.notificationType,
    category: wire.category,
    message: wire.message,
    xCoord: wire.xCoord ?? null,
    yCoord: wire.yCoord ?? null,
    subjectPlayerId: wire.subjectPlayerId ?? null,
  };
}

/**
 * The player's digest: what changed for them in the round that just closed.
 *
 * Empty in a game's first round, and in any round where nothing happened to them. No game or player is sent — the server reads both from the game token, so
 * nobody can ask for another player's digest.
 */
export async function getPlayerNotifications(): Promise<PlayerNotification[]> {
  const { data } = await http.get<PlayerNotificationFeedWireDto>("/notifications");

  return (data.notifications ?? [])
    .map(normalizePlayerNotification)
    .filter((notification): notification is PlayerNotification => notification != null);
}
