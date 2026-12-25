/** The branch a unit serves in, named as the population's service assets are. */
export type UnitService = "Army" | "Navy" | "Airforce";

export type UnitServiceFilter = UnitService | "All";

export interface UnitTemplateFilter {
  service: UnitServiceFilter;
  searchText: string;
}

export const NO_UNIT_TEMPLATE_FILTER: UnitTemplateFilter = { service: "All", searchText: "" };

export interface UnlockedUnitTemplate {
  id: number;
  displayName: string;
  description: string;
  service: UnitService;
  imageSrc: string | undefined;
  /** The code of the organisation tag its Forces are sized and led by. */
  organisationCode: string;
  hitpoints: number;
  power: number;
  campaignMovement: number;
  sight: number;
  carryingCapacity: number;
}

/** A Force the player has asked to recruit. */
export interface RecruitForceOrder {
  unitTemplateId: number;
  troops: number;
}

export const UNIT_SERVICES: readonly { service: UnitService; iconSrc: string }[] = [
  { service: "Army", iconSrc: "/resources/other/army.svg" },
  { service: "Navy", iconSrc: "/resources/other/navy.svg" },
  { service: "Airforce", iconSrc: "/resources/other/airforce.svg" },
];

/** The templates in the chosen service whose name contains the search text, ignoring case and surrounding space. */
export function filterUnitTemplates(templates: readonly UnlockedUnitTemplate[], { service, searchText }: UnitTemplateFilter): readonly UnlockedUnitTemplate[] {
  const needle = searchText.trim().toLowerCase();

  return templates.filter(
    (template) => (service === "All" || template.service === service) && template.displayName.toLowerCase().includes(needle),
  );
}
