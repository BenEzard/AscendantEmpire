import type { InformationCategory, PlayerNotification, PlayerNotificationType } from "../api/notificationsApi";
import { buildInformationalNotificationGroups } from "../informationalNotifications";

// The informational half of the panel: server-composed lines, grouped by the category they belong to.
//
// Deliberately not tested: the sentences themselves, which the server owns and pins without a database.

function notification(
  category: InformationCategory,
  message: string,
  notificationType: PlayerNotificationType = "TechnologyDiscovered",
): PlayerNotification {
  return { notificationType, category, message, xCoord: null, yCoord: null, subjectPlayerId: null };
}

describe("buildInformationalNotificationGroups", () => {
  it("puts a Technology notification in the research group", () => {
    const groups = buildInformationalNotificationGroups([notification("Technology", "Technology discovered: Pottery")]);

    expect(groups).toHaveLength(1);
    expect(groups[0].type).toBe("research");
    expect(groups[0].label).toBe("Research");
  });

  it("drops a notification whose category has no group and keeps the rest", () => {
    const groups = buildInformationalNotificationGroups([
      notification("Technology", "Technology discovered: Pottery"),
      notification("Espionage" as InformationCategory, "Something the client has never heard of"),
    ]);

    expect(groups.map((group) => group.type)).toEqual(["research"]);
    expect(groups[0].items).toHaveLength(1);
  });

  it("returns no groups for an empty feed", () => {
    expect(buildInformationalNotificationGroups([])).toEqual([]);
  });

  it("carries the server's message through as the item label", () => {
    const groups = buildInformationalNotificationGroups([
      notification("Technology", "New Technologies are available for research: Bronze Working, Pottery", "TechnologiesAvailable"),
    ]);

    expect(groups[0].items[0].label).toBe("New Technologies are available for research: Bronze Working, Pottery");
  });

  it("gives an informational item no action and no location, because it asks for nothing", () => {
    const groups = buildInformationalNotificationGroups([notification("Technology", "Technology discovered: Pottery")]);

    expect(groups[0].items[0].action).toEqual({ kind: "none" });
    expect(groups[0].items[0].location).toBeUndefined();
  });

  it("opens the introduction of the people a notification is about", () => {
    const groups = buildInformationalNotificationGroups([{ ...notification("Diplomacy", "Rome has made contact with you", "FirstContact"), subjectPlayerId: 7 }]);

    expect(groups[0].type).toBe("diplomacy-news");
    expect(groups[0].items[0].action).toEqual({ kind: "open-introduction", playerId: 7 });
  });

  it("shows the portrait of the ruler a notification is about, and nothing until it is known", () => {
    const firstContact = { ...notification("Diplomacy", "Rome has made contact with you", "FirstContact"), subjectPlayerId: 7 };

    const known = buildInformationalNotificationGroups([firstContact], new Map([[7, "/portraits/rome.png"]]));
    const unknown = buildInformationalNotificationGroups([firstContact], new Map([[7, ""]]));

    expect(known[0].items[0].iconSrc).toBe("/portraits/rome.png");
    expect(unknown[0].items[0].iconSrc).toBeUndefined();
  });

  it("keeps several notifications of one category in one group, in the order the server sent them", () => {
    const groups = buildInformationalNotificationGroups([
      notification("Technology", "Technology discovered: Pottery"),
      notification("Technology", "New Technology is available for research: Bronze Working", "TechnologiesAvailable"),
    ]);

    expect(groups).toHaveLength(1);
    expect(groups[0].items.map((item) => item.label)).toEqual([
      "Technology discovered: Pottery",
      "New Technology is available for research: Bronze Working",
    ]);
  });

  it("gives every item a distinct id, so one cannot collide with another's", () => {
    const groups = buildInformationalNotificationGroups([
      notification("Technology", "Technology discovered: Pottery"),
      notification("Technology", "New Technology is available for research: Bronze Working", "TechnologiesAvailable"),
    ]);

    const ids = groups[0].items.map((item) => item.id);

    expect(new Set(ids).size).toBe(ids.length);
  });
});
