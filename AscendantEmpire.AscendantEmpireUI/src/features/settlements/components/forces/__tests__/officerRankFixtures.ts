import type { OfficerRank } from "@/features/game/advisors/military/militaryApi";
import type { DomainType } from "@/features/unitdesign/types/UnitComponent";

const TITLES = ["Lieutenant", "Captain", "Major"];

/** Ranks the player has unlocked and in use, lowest first, each able to lead this many troops. Null is no limit. */
export function officerRanks(movementDomain: DomainType, limits: readonly (number | null)[]): OfficerRank[] {
  return limits.map((maxSoldiers, index) => ({
    movementDomain,
    level: index + 1,
    title: TITLES[index],
    maxSoldiers,
    maxAttachedSpecialists: 1,
    inUse: true,
    isUnlocked: true,
    unlockingTechnologyNames: [],
  }));
}
