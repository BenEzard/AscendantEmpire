import type { BattleDeploymentArea } from "@/features/game/api/playerBattleMapApi";

export type NotificationGroupType =
  | "force-in-peril"
  | "force-to-deploy"
  | "unit-needs-orders"
  | "force-has-orders"
  | "battles"
  | "sighting-reports"
  | "trade-opportunity"
  | "city-under-siege"
  | "research"
  | "military-news"
  | "diplomacy-news"
  | "domestic-news";

export interface NotificationGroupTypeMeta {
  label: string;
  displayOrder: number;
}

export const notificationGroupTypeMeta: Record<NotificationGroupType, NotificationGroupTypeMeta> = {
  // First of all: a Force about to be lost outweighs anything else the player has outstanding.
  "force-in-peril": { label: "Forces in peril", displayOrder: 5 },
  "force-to-deploy": { label: "Forces to deploy", displayOrder: 7 },
  "unit-needs-orders": { label: "Forces need orders", displayOrder: 10 },
  "force-has-orders": { label: "Forces have orders", displayOrder: 11 },
  "battles": { label: "Battles", displayOrder: 12 },
  // Straight after orders: what other players were seen doing is the other thing a player needs before deciding their own moves.
  "sighting-reports": { label: "Sightings", displayOrder: 15 },
  "city-under-siege": { label: "City Under Siege", displayOrder: 20 },
  "trade-opportunity": { label: "Trade Opportunities", displayOrder: 30 },
  // Holds both the outstanding project choice and the Technology category's news, so everything about research sits in one place.
  "research": { label: "Research", displayOrder: 40 },
  // The remaining informational groups, after every group that asks for something. None can have items today; a group with none is dropped, so they never
  // render — they are here so a new informational category needs no change on this side.
  "military-news": { label: "Military", displayOrder: 50 },
  "diplomacy-news": { label: "Diplomacy", displayOrder: 70 },
  "domestic-news": { label: "Domestic Management", displayOrder: 80 },
};

export interface NotificationLocation {
  x: number;
  y: number;
}

export type NotificationItemAction =
  | { kind: "open-dialog"; dialog: "unit-orders" | "trade" | "city" | "research"; payload?: unknown }
  /** Selects the Force on its tile, as if the player had picked it out of the selection bar. */
  | { kind: "select-force"; forceId: number; recordTypeId: number }
  /** Shows everything learned about a people the player has met. */
  | { kind: "open-introduction"; playerId: number }
  /** Opens the battle map of a campaign tile. */
  | { kind: "open-battle-map"; x: number; y: number }
  /** Selects a Unit on the open battle map, by its id in that battle. */
  | { kind: "select-battle-unit"; battleUnitId: number }
  /** Opens the open battle map's Deployment tab at the Forces waiting to be deployed in one area. */
  | { kind: "show-deployment"; area: BattleDeploymentArea }
  | { kind: "none" };

export interface NotificationItem {
  id: string;
  label: string;
  /** A secondary line beneath the label — the round a sighting happened in, say. */
  detail?: string;
  iconSrc?: string;
  iconAlt?: string;
  location?: NotificationLocation;
  action?: NotificationItemAction;
  isHandled: boolean;
  /** Marked with an exclamation and listed ahead of the rest of its group. */
  isHighPriority?: boolean;
  /** A Force's health, drawn as its health bar. Absent for items that are not about a Force. */
  health?: NotificationForceHealth;
}

export interface NotificationForceHealth {
  healthy: number;
  injured: number;
  initialStrength: number;
}

export interface NotificationGroup {
  type: NotificationGroupType;
  label: string;
  iconSrc?: string;
  iconAlt?: string;
  items: NotificationItem[];
}
