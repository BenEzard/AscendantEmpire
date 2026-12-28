import { useMemo } from "react";

import { useForceOrganisationsQuery } from "@/features/settlements/hooks/useForceOrganisations";
import { useUnlockedUnitTemplatesQuery } from "@/features/settlements/hooks/useUnlockedUnitTemplates";

import type { DivisibleUnit, FieldedUnit } from "./SplitFormationsDialog";

/** The units with their design and organisation. One whose organisation has not loaded, or cannot be, is left out. */
export function useDivisibleUnits(
  gameId: number | undefined,
  playerId: number | undefined,
  units: readonly FieldedUnit[],
): { divisibleUnits: DivisibleUnit[]; isLoading: boolean } {
  const templatesQuery = useUnlockedUnitTemplatesQuery(gameId, playerId);
  const templates = templatesQuery.data;

  const organisationCodes = useMemo(() => {
    const fieldedTemplateIds = new Set(units.map((unit) => unit.unitTemplateId));
    const codes = (templates ?? []).filter((template) => fieldedTemplateIds.has(template.id)).map((template) => template.organisationCode);

    return [...new Set(codes.filter((code) => code != null))].sort();
  }, [templates, units]);

  const organisationsQuery = useForceOrganisationsQuery(gameId, playerId, organisationCodes);
  const organisations = organisationsQuery.data;

  const divisibleUnits = units.flatMap((unit): DivisibleUnit[] => {
    const template = templates?.find((candidate) => candidate.id === unit.unitTemplateId);
    const organisation = template?.organisationCode == null ? undefined : organisations?.get(template.organisationCode);

    return template == null || organisation == null ? [] : [{ unit, template, organisation }];
  });

  // isLoading rather than isPending, which stays true for a query with no organisations to ask about.
  return { divisibleUnits, isLoading: templatesQuery.isLoading || organisationsQuery.isLoading };
}
