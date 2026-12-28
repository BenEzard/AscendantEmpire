import { useMemo } from "react";

import { Alert, Modal, Spinner } from "@/components/ui";
import { describeSplit } from "@/features/game/hooks/useSplitForce";
import { useForceOrganisationsQuery } from "@/features/settlements/hooks/useForceOrganisations";
import { useUnlockedUnitTemplatesQuery } from "@/features/settlements/hooks/useUnlockedUnitTemplates";

import SplitForceDialog from "./SplitForceDialog";
import SplitFormationsDialog, { type DivisibleUnit, type FieldedUnit } from "./SplitFormationsDialog";

export interface SplitSelectedForceDialogProps {
  /** Every unit of the Force being split. Null closes the dialog. */
  units: readonly FieldedUnit[] | null;
  /** Given when a Command is being divided for its battle. See `SplitFormationsDialog`. */
  battleGroupNumberByUnitId?: ReadonlyMap<number, number | null>;
  gameId: number | undefined;
  playerId: number | undefined;
  onClose: () => void;
  /** Called once the split has happened, with a message to tell the player so. */
  onSplit?: (message: string) => void;
}

/** Opens the dialog that suits the Force: a row of groups for an unled unit by itself, and a tree of formations for anything else. */
export default function SplitSelectedForceDialog({ units, ...props }: SplitSelectedForceDialogProps) {
  return units == null || units.length === 0 ? null : <OpenSplitDialog units={units} {...props} />;
}

function OpenSplitDialog({
  units,
  battleGroupNumberByUnitId,
  gameId,
  playerId,
  onClose,
  onSplit,
}: SplitSelectedForceDialogProps & { units: readonly FieldedUnit[] }) {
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

  if (divisibleUnits.length < units.length) {
    // isLoading rather than isPending, which stays true for a query with no organisations to ask about.
    const isLoading = templatesQuery.isLoading || organisationsQuery.isLoading;

    return (
      <Modal open title="Split Force" onClose={onClose} size="lg" panelClassName="thick-border-modal">
        {isLoading ? <Spinner /> : <Alert variant="danger">This force's organisation could not be loaded.</Alert>}
      </Modal>
    );
  }

  const [{ unit, template, organisation }] = divisibleUnits;

  if (battleGroupNumberByUnitId == null && divisibleUnits.length === 1 && organisation.kind === "unled") {
    return (
      <SplitForceDialog
        show
        gameId={gameId}
        playerId={playerId}
        forceId={unit.id}
        unitImageSrc={template.imageSrc}
        onClose={onClose}
        onSplit={(result) => onSplit?.(describeSplit(result))}
      />
    );
  }

  return (
    <SplitFormationsDialog
      units={divisibleUnits}
      battleGroupNumberByUnitId={battleGroupNumberByUnitId}
      gameId={gameId}
      playerId={playerId}
      onClose={onClose}
      onSplit={onSplit}
    />
  );
}
