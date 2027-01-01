// API service for the Military Advisor's per-player configuration: officer rank ladders and organisation
// structures. Thin wrappers over the shared axios `http` client (which carries the game token, so the
// backend reads the game/player from it — nothing player-scoped is sent in these payloads).
//
// Enums round-trip as their string names (the API registers a JsonStringEnumConverter), so DomainType
// values like "Land" pass straight through without translation.

import { http } from "@/api/http";

import type { DomainType } from "@/features/unitdesign/types/UnitComponent";

/** One officer rank level, within a movement domain, as the server reports it (mirrors OfficerRankView). */
export interface OfficerRank {
  movementDomain: DomainType;
  /** 1-based seniority level. */
  level: number;
  title: string;
  /** Hard soldier ceiling, or null for the top rank (no ceiling of its own). */
  maxSoldiers: number | null;
  maxAttachedSpecialists: number;
  inUse: boolean;
  /** Whether the player has earned this level; the server owns this and only an unlocked level can be in use. */
  isUnlocked: boolean;
  /** Technologies that would unlock this level, any one being enough. Empty once unlocked, or when nothing unlocks it. */
  unlockingTechnologyNames: string[];
}

/** The part of an officer rank the player may change and the server accepts (mirrors SaveOfficerRankDto). */
export interface SaveOfficerRank {
  movementDomain: DomainType;
  level: number;
  title: string;
  inUse: boolean;
}

/** Get the calling player's officer rank ladders across all domains (under a `ranks` envelope). */
export async function getOfficerRanks(): Promise<OfficerRank[]> {
  const { data } = await http.get<{ ranks: OfficerRank[] }>("/military/officer-ranks");
  return data.ranks;
}

/** Bulk-save the officer rank ladders. Rows must already exist; titles and in-use flags are updated (a blank title keeps the stored one), and the in-use levels must stay contiguous from level 1. */
export async function saveOfficerRanks(ranks: SaveOfficerRank[]): Promise<void> {
  await http.put("/military/officer-ranks", ranks);
}

/** How formations under an organisation tag are led (mirrors the C# LeadershipModel enum by name). */
export type LeadershipModel = "Commissioned" | "Unled";

/** A MilitaryOrganisationalGroup tag offered in the Military Organisation page's list. */
export interface OrganisationTag {
  id: number;
  code: string;
  displayName: string;
  /** The tag's movement domain, or null if it hasn't been assigned one. */
  movementDomain: DomainType | null;
  /** The tag's leadership model; null when unspecified (treated as commissioned). */
  leadershipModel: LeadershipModel | null;
  /** The indivisible group size (quantum) for an Unled tag; null otherwise. */
  unledBaseSize: number | null;
  /** The size an unled unit takes when created without an explicit choice; null unless unled. */
  unledDefaultSize: number | null;
  /** The largest a single unled unit may be; null unless unled. */
  unledMaxSize: number | null;
  /** Whether its troops count towards the most a Command's commander may lead. */
  countsTowardsCommandLimit: boolean;
}

/** Get the organisation tags, ordered by display name (under a `tags` envelope). */
export async function getOrganisationTags(): Promise<OrganisationTag[]> {
  const { data } = await http.get<{ tags: OrganisationTag[] }>("/military/organisation-tags");
  return data.tags;
}

/** One tier of an organisation structure (mirrors OrganisationTierView / SaveOrganisationTierDto). */
export interface OrganisationTier {
  /** 1-based tier index, smallest first. */
  tierIndex: number;
  name: string;
  /** Null on a tier saved before plurals were stored; a save must supply one. */
  namePlural: string | null;
  /** Tier 1: base soldier count. Tiers above: fan-out of the tier below. */
  multiplier: number;
}

/** A player's organisation hierarchy for one tag (mirrors OrganisationStructureView). */
export interface OrganisationStructure {
  tagId: number;
  tagCode: string;
  tagDisplayName: string;
  /** The tag's movement domain, or null if it has none. */
  movementDomain: DomainType | null;
  /** Maximum tiers allowed — the domain's unlocked in-use rank count, floored at 1 and capped at the maximum tier count. */
  maxTiers: number;
  /** In-use officer rank titles for the domain, in level order (index 0 = level 1); empty if no domain. */
  rankTitles: string[];
  /** Soldier ceilings aligned entry for entry with rankTitles; null means no ceiling (the top rank). */
  rankMaxSoldiers: (number | null)[];
  /** True when these tiers are the code default rather than a saved hierarchy. */
  isDefault: boolean;
  tiers: OrganisationTier[];
}

/** Get the player's structure for a tag (returns the code default, unsaved, when none is saved). */
export async function getOrganisationStructure(tagId: number): Promise<OrganisationStructure> {
  const { data } = await http.get<OrganisationStructure>(`/military/organisation-structures/${tagId}`);
  return data;
}

/** Save (create or replace) the player's structure for a tag. */
export async function saveOrganisationStructure(tagId: number, tiers: OrganisationTier[]): Promise<void> {
  await http.put(`/military/organisation-structures/${tagId}`, { tiers });
}
