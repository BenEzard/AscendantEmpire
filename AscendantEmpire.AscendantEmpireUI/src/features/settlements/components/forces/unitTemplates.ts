import { resolveUnitMapImageSrc } from "@/features/map/util/unitDisplayImageResolver";
import type { TemplateSummary } from "@/features/unitdesign/api/templatesApi";
import { rawToScaled, type DamageProfile, type DomainType } from "@/features/unitdesign/types/UnitComponent";

const DESIGNER_IMAGE_ROOT = "/unit-design/";

export type UnitDomainFilter = DomainType | "All";

export interface UnitTemplateFilter {
  domain: UnitDomainFilter;
  searchText: string;
}

export const NO_UNIT_TEMPLATE_FILTER: UnitTemplateFilter = { domain: "All", searchText: "" };

/** A template the player may recruit from: a global one they have unlocked, or one of their own designs. */
export interface UnlockedUnitTemplate {
  id: number;
  displayName: string;
  /** Null when there is nothing to show. */
  description: string | null;
  movementDomain: DomainType;
  imageSrc: string | undefined;
  /** For anywhere drawn bigger than the map's sprites; the same picture as `imageSrc` when no larger version exists. */
  largeImageSrc: string | undefined;
  /** The code of the organisation tag its Forces are sized and led by. Null when it has none, and so cannot be recruited. */
  organisationCode: string | null;
  hitpoints: number;
  power: number;
  campaignMovement: number;
  battleMovement: number;
  sight: number;
  detection: number;
  visibility: number;
  weight: number;
  carryingCapacity: number;
  /** Raw fixed-point, unlike the figures above, as the unit designer's own damage profiles are. */
  attack: DamageProfile;
  /** Raw fixed-point, as `attack` is. */
  resistance: DamageProfile;
}

/** A Force the player has asked to recruit. */
export interface RecruitForceOrder {
  unitTemplateId: number;
  troops: number;
}

/** The server's templates as the dialog shows them, sorted by display name and leaving out any that were never compiled. */
export function toUnlockedUnitTemplates(templates: readonly TemplateSummary[]): readonly UnlockedUnitTemplate[] {
  const unlocked = templates.flatMap<UnlockedUnitTemplate>(({ id, displayName, description, mapImagePath, stats }) => {
    if (stats == null) {
      return [];
    }

    return {
      id,
      displayName,
      description: description?.trim() || null,
      movementDomain: stats.movementDomain,
      imageSrc: resolveTemplateImageSrc(mapImagePath),
      largeImageSrc: resolveUnitMapImageSrc(mapImagePath.replace("_40px.", "_120px.")) ?? resolveTemplateImageSrc(mapImagePath),
      organisationCode: stats.organisationTagCode,
      hitpoints: rawToScaled(stats.hitpoints),
      power: rawToScaled(stats.power),
      campaignMovement: rawToScaled(stats.campaignMovementPoints),
      battleMovement: rawToScaled(stats.battlefieldMovementPoints),
      sight: Math.floor(rawToScaled(stats.totalSight)),
      detection: rawToScaled(stats.totalDetection),
      visibility: rawToScaled(stats.totalVisibility),
      weight: rawToScaled(stats.totalWeight),
      carryingCapacity: rawToScaled(stats.carryingCapacity),
      attack: stats.attack,
      resistance: stats.resistance,
    };
  });

  return unlocked.sort((left, right) => left.displayName.localeCompare(right.displayName));
}

/** A player's own design stores its base's artwork, which is served from public/ rather than bundled with the map sprites. */
function resolveTemplateImageSrc(mapImagePath: string): string | undefined {
  return resolveUnitMapImageSrc(mapImagePath) ?? (mapImagePath.startsWith(DESIGNER_IMAGE_ROOT) ? mapImagePath : undefined);
}

/** The templates in the chosen domain whose name contains the search text, ignoring case and surrounding space. */
export function filterUnitTemplates(templates: readonly UnlockedUnitTemplate[], { domain, searchText }: UnitTemplateFilter): readonly UnlockedUnitTemplate[] {
  const needle = searchText.trim().toLowerCase();

  return templates.filter(
    (template) => (domain === "All" || template.movementDomain === domain) && template.displayName.toLowerCase().includes(needle),
  );
}
