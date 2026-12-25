import { useMemo, useRef, useState, type KeyboardEvent } from "react";

import { Button, CollapsibleSection, ConfirmDialog, Modal } from "@/components/ui";
import { useForceOrganisationsQuery } from "@/features/settlements/hooks/useForceOrganisations";

import HierarchyPanel from "./HierarchyPanel";
import RecruitmentOptionsPanel from "./RecruitmentOptionsPanel";
import { defaultForceSize, legalForceSizes } from "./forceOrganisation";
import { INITIAL_COLLAPSE_STATE, type HierarchyForce } from "./hierarchyTree";
import { loosenOrganisationForDemo } from "./mockOrganisations";
import { MOCK_ORGANISATION_CODES, MOCK_UNIT_TEMPLATES } from "./mockUnitTemplates";
import { NO_UNIT_TEMPLATE_FILTER, type RecruitForceOrder, type UnlockedUnitTemplate } from "./unitTemplates";

/** What the dialog is recruiting: a single Force, or a Command. */
export type CreateForcesMode = "force" | "command";

type CreateForcesSection = "recruitment-options" | "logistics" | "hierarchy";

export interface CreateForcesDialogProps {
  /** Which kind it was opened to recruit. Null closes the dialog. */
  mode: CreateForcesMode | null;
  gameId: number | undefined;
  playerId: number | undefined;
  onClose: () => void;
  /** Called with the Force to recruit, just before the dialog closes itself. */
  onRecruitForce: (order: RecruitForceOrder) => void;
}

/** Wider than Modal's `xl` preset, which the Settlement Manager this opens over uses. */
const DIALOG_WIDTH_PX = 1400;

/** Taller than the Settlement Manager's content, but never past the viewport. */
const CONTENT_HEIGHT = "min(640px, calc(100vh - 11rem))";

const TITLES: Record<CreateForcesMode, string> = {
  force: "Recruit Force",
  command: "Recruit Command",
};

/** Recruits a Force or a Command in a settlement, opened over the Settlement Manager. */
export default function CreateForcesDialog({ mode, ...props }: CreateForcesDialogProps) {
  return mode == null ? null : <OpenCreateForcesDialog mode={mode} {...props} />;
}

/**
 * The dialog while open: Recruitment Options, Logistics, and for a Command its Hierarchy.
 *
 * Only one section is open at a time. Mounted afresh with each opening, so the dialog always starts on Recruitment Options.
 *
 * Keys pressed in it stop here, so Escape closes only this dialog and the Settlement Manager's page shortcuts stay quiet beneath it.
 */
function OpenCreateForcesDialog({ mode, gameId, playerId, onClose, onRecruitForce }: CreateForcesDialogProps & { mode: CreateForcesMode }) {
  const [openSection, setOpenSection] = useState<CreateForcesSection | null>("recruitment-options");
  // Held here because folding a section away unmounts it.
  const [filter, setFilter] = useState(NO_UNIT_TEMPLATE_FILTER);
  const [selectedTemplateId, setSelectedTemplateId] = useState<number | null>(null);
  // Null until the player moves the slider, so the default follows once the organisation loads.
  const [chosenTroops, setChosenTroops] = useState<number | null>(null);
  const [hierarchyForces, setHierarchyForces] = useState<readonly HierarchyForce[]>([]);
  const [nextForceId, setNextForceId] = useState(1);
  const [collapse, setCollapse] = useState(INITIAL_COLLAPSE_STATE);
  const [isConfirmingClose, setIsConfirmingClose] = useState(false);
  const sectionsRef = useRef<HTMLDivElement>(null);

  const organisations = useForceOrganisationsQuery(gameId, playerId, MOCK_ORGANISATION_CODES);

  const selectedTemplate = MOCK_UNIT_TEMPLATES.find((template) => template.id === selectedTemplateId) ?? null;
  const playerOrganisation = selectedTemplate == null ? undefined : organisations.data?.get(selectedTemplate.organisationCode);
  const organisation = useMemo(() => (playerOrganisation == null ? undefined : loosenOrganisationForDemo(playerOrganisation)), [playerOrganisation]);
  const forceSizes = useMemo(() => (organisation == null ? [] : legalForceSizes(organisation)), [organisation]);
  const troops = chosenTroops ?? (organisation == null ? 0 : defaultForceSize(organisation));

  let sizingHint: string | null = null;

  if (selectedTemplate != null && organisations.isLoading) {
    sizingHint = "Loading your military organisation…";
  } else if (organisation?.kind === "commissioned" && forceSizes.length === 1) {
    sizingHint = "Larger forces need more tiers in your Military Organisation, which higher officer ranks unlock.";
  }

  let sizingError: string | null = null;

  if (organisations.isError) {
    sizingError = "Your military organisation could not be loaded.";
  } else if (selectedTemplate != null && organisations.data != null && organisation == null) {
    sizingError = "This unit has no military organisation.";
  }

  function selectTemplate(template: UnlockedUnitTemplate) {
    if (template.id === selectedTemplateId) {
      return;
    }

    setSelectedTemplateId(template.id);
    setChosenTroops(null);
  }

  function confirmForce() {
    if (selectedTemplate == null || organisation == null) {
      return;
    }

    if (mode === "force") {
      onRecruitForce({ unitTemplateId: selectedTemplate.id, troops });
      onClose();

      return;
    }

    setHierarchyForces((forces) => [...forces, { id: nextForceId, template: selectedTemplate, organisation, troops }]);
    setNextForceId(nextForceId + 1);
    setOpenSection("hierarchy");
    keepFocusInDialog();
  }

  function removeForce(forceId: number) {
    setHierarchyForces((forces) => forces.filter((force) => force.id !== forceId));
    keepFocusInDialog();
  }

  function requestClose() {
    if (hierarchyForces.length > 0) {
      setIsConfirmingClose(true);
    } else {
      onClose();
    }
  }

  function cancelClose() {
    setIsConfirmingClose(false);
    keepFocusInDialog();
  }

  function handleKeyDown(event: KeyboardEvent) {
    event.stopPropagation();

    if (event.key !== "Escape") {
      return;
    }

    if (isConfirmingClose) {
      cancelClose();
    } else {
      requestClose();
    }
  }

  // For when the button just pressed is about to go: focus would fall out of the dialog, and Escape would then reach the Settlement Manager beneath.
  function keepFocusInDialog() {
    sectionsRef.current?.focus();
  }

  function toggleSection(section: CreateForcesSection) {
    setOpenSection((open) => (open === section ? null : section));
  }

  return (
    <div className="contents" onKeyDown={handleKeyDown}>
      <Modal
        open
        title={TITLES[mode]}
        onClose={requestClose}
        width={DIALOG_WIDTH_PX}
        panelClassName="thick-border-modal"
        footer={
          <Button variant="secondary" onClick={requestClose}>
            Cancel
          </Button>
        }>
        <div className="overflow-y-auto" style={{ height: CONTENT_HEIGHT }}>
          <div ref={sectionsRef} tabIndex={-1} className="flex h-full flex-col outline-none [&>section+section]:border-t-0">
            <CollapsibleSection
              title="Recruitment Options"
              isOpen={openSection === "recruitment-options"}
              onToggle={() => toggleSection("recruitment-options")}
              fillHeight>
              <RecruitmentOptionsPanel
                templates={MOCK_UNIT_TEMPLATES}
                filter={filter}
                onFilterChange={setFilter}
                selectedTemplateId={selectedTemplateId}
                onSelect={selectTemplate}
                forceSizes={forceSizes}
                troops={troops}
                onTroopsChange={setChosenTroops}
                onConfirm={confirmForce}
                sizingError={sizingError}
                sizingHint={sizingHint}
              />
            </CollapsibleSection>
            <CollapsibleSection title="Logistics" isOpen={openSection === "logistics"} onToggle={() => toggleSection("logistics")} fillHeight>
              <p className="p-4 text-center text-sm text-slate-500">Nothing to show here yet.</p>
            </CollapsibleSection>
            {mode === "command" ? (
              <CollapsibleSection title="Hierarchy" isOpen={openSection === "hierarchy"} onToggle={() => toggleSection("hierarchy")} fillHeight>
                <HierarchyPanel forces={hierarchyForces} onRemoveForce={removeForce} collapse={collapse} onCollapseChange={setCollapse} />
              </CollapsibleSection>
            ) : null}
          </div>
        </div>
      </Modal>
      <ConfirmDialog
        open={isConfirmingClose}
        title="Discard Command"
        message="The forces you have added to this Command will be lost."
        confirmLabel="Discard"
        cancelLabel="Keep Editing"
        onConfirm={onClose}
        onCancel={cancelClose}
      />
    </div>
  );
}
