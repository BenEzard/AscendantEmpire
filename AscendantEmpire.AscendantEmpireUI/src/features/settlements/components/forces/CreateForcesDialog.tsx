import { useMemo, useRef, useState, type KeyboardEvent } from "react";

import { Alert, Button, CollapsibleSection, ConfirmDialog, Modal } from "@/components/ui";
import { useForceOrganisationsQuery } from "@/features/settlements/hooks/useForceOrganisations";
import { useRecruitCommandMutation, useRecruitUnitMutation } from "@/features/settlements/hooks/useRecruitUnit";
import { useUnlockedUnitTemplatesQuery } from "@/features/settlements/hooks/useUnlockedUnitTemplates";

import HierarchyPanel from "./HierarchyPanel";
import RecruitmentOptionsPanel from "./RecruitmentOptionsPanel";
import { defaultForceSize, legalForceSizes } from "./forceOrganisation";
import { INITIAL_COLLAPSE_STATE, type HierarchyForce } from "./hierarchyTree";
import { NO_UNIT_TEMPLATE_FILTER, type UnlockedUnitTemplate } from "./unitTemplates";

/** What the dialog is recruiting: a single Unit, or a Command. */
export type CreateForcesMode = "unit" | "command";

type CreateForcesSection = "recruitment-options" | "logistics" | "hierarchy";

export interface CreateForcesDialogProps {
  /** Which kind it was opened to recruit. Null closes the dialog. */
  mode: CreateForcesMode | null;
  gameId: number | undefined;
  playerId: number | undefined;
  /** The settlement recruiting. Null while none is open. */
  settlementId: number | null;
  onClose: () => void;
  /** Called once a Unit or Command has been recruited, with a message to tell the player so. */
  onUnitRecruited: (message: string) => void;
}

/** Wider than Modal's `xl` preset, which the Settlement Manager this opens over uses. */
const DIALOG_WIDTH_PX = 1400;

/** Taller than the Settlement Manager's content, but never past the viewport. */
const CONTENT_HEIGHT = "min(640px, calc(100vh - 11rem))";

const NO_TEMPLATES: readonly UnlockedUnitTemplate[] = [];

const TITLES: Record<CreateForcesMode, string> = {
  unit: "Recruit Unit",
  command: "Recruit Command",
};

/** Recruits a Unit or a Command in a settlement, opened over the Settlement Manager. */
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
function OpenCreateForcesDialog({
  mode,
  gameId,
  playerId,
  settlementId,
  onClose,
  onUnitRecruited,
}: CreateForcesDialogProps & { mode: CreateForcesMode }) {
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

  const templatesQuery = useUnlockedUnitTemplatesQuery(gameId, playerId);
  const templates = templatesQuery.data ?? NO_TEMPLATES;
  const organisationCodes = useMemo(
    () => [...new Set(templates.map((template) => template.organisationCode).filter((code) => code != null))].sort(),
    [templates],
  );
  const organisations = useForceOrganisationsQuery(gameId, playerId, organisationCodes);

  const recruitment = useRecruitUnitMutation(gameId, playerId, ({ unitTemplateId, troops: recruitedTroops }) => {
    const name = templates.find((template) => template.id === unitTemplateId)?.displayName ?? "Unit";
    onUnitRecruited(`${name} recruited with ${recruitedTroops.toLocaleString()} troops.`);
  });

  const commandRecruitment = useRecruitCommandMutation(gameId, playerId, ({ units }) => {
    const totalTroops = units.reduce((total, unit) => total + unit.troops, 0);
    onUnitRecruited(`Command recruited with ${units.length} ${units.length === 1 ? "unit" : "units"} and ${totalTroops.toLocaleString()} troops.`);
  });

  const isRecruiting = recruitment.isPending || commandRecruitment.isPending;
  const recruitmentError = recruitment.error ?? commandRecruitment.error;

  const selectedTemplate = templates.find((template) => template.id === selectedTemplateId) ?? null;
  const selectedOrganisationCode = selectedTemplate?.organisationCode ?? null;
  const organisation = selectedOrganisationCode == null ? undefined : organisations.data?.get(selectedOrganisationCode);
  const forceSizes = useMemo(() => (organisation == null ? [] : legalForceSizes(organisation)), [organisation]);
  const troops = chosenTroops ?? (organisation == null ? 0 : defaultForceSize(organisation));

  let templatesMessage: string | null = null;

  if (templatesQuery.isError) {
    templatesMessage = "Your units could not be loaded.";
  } else if (templatesQuery.isPending) {
    templatesMessage = "Loading your units…";
  } else if (templates.length === 0) {
    templatesMessage = "You have no units to recruit yet.";
  }

  const sizingHint =
    organisation?.kind === "commissioned" && forceSizes.length === 1
      ? "Larger forces need more tiers in your Military Organisation, which higher officer ranks unlock."
      : undefined;

  let sizingError: string | null = null;

  if (organisations.isError) {
    sizingError = "Your military organisation could not be loaded.";
  } else if (selectedTemplate != null && organisation == null && (selectedOrganisationCode == null || organisations.data != null)) {
    sizingError = "This unit has no military organisation.";
  } else if (organisation != null && forceSizes.length === 0) {
    sizingError = "This unit's smallest formation is larger than your officers can lead. Make it smaller in your Military Organisation.";
  }

  function selectTemplate(template: UnlockedUnitTemplate) {
    if (template.id === selectedTemplateId) {
      return;
    }

    setSelectedTemplateId(template.id);
    setChosenTroops(null);

    // Resetting a request still running would let it be sent twice.
    if (recruitment.isError) {
      recruitment.reset();
    }
  }

  function confirmForce() {
    if (selectedTemplate == null || organisation == null) {
      return;
    }

    if (mode === "unit") {
      if (settlementId != null) {
        // Closed from here rather than the hook, so an answer that arrives after the player has cancelled cannot close a dialog opened since.
        recruitment.mutate({ settlementId, unitTemplateId: selectedTemplate.id, troops }, { onSuccess: onClose });
        keepFocusInDialog();
      }

      return;
    }

    setHierarchyForces((forces) => [...forces, { id: nextForceId, template: selectedTemplate, organisation, troops }]);
    setNextForceId(nextForceId + 1);
    clearCommandRefusal();
    setOpenSection("hierarchy");
    keepFocusInDialog();
  }

  function confirmCommand() {
    if (settlementId == null) {
      return;
    }

    const units = hierarchyForces.map((force) => ({ unitTemplateId: force.template.id, troops: force.troops }));
    commandRecruitment.mutate({ settlementId, units }, { onSuccess: onClose });
    keepFocusInDialog();
  }

  function removeForce(forceId: number) {
    setHierarchyForces((forces) => forces.filter((force) => force.id !== forceId));
    clearCommandRefusal();
    keepFocusInDialog();
  }

  /** The refusal was about the Command as it was sent, so it goes once the Command changes. */
  function clearCommandRefusal() {
    if (commandRecruitment.isError) {
      commandRecruitment.reset();
    }
  }

  function requestClose() {
    // Too late to discard a Command already sent, and closing would lose it if it is refused.
    if (commandRecruitment.isPending) {
      return;
    }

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

  // For when the button just pressed is about to go or be disabled: focus would fall out of the dialog, and Escape would then reach the Settlement Manager beneath.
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
          <>
            <Button variant="secondary" disabled={commandRecruitment.isPending} onClick={requestClose}>
              Cancel
            </Button>
            {/* Off while Hierarchy is open, where the unit and size it would recruit are out of sight. */}
            <Button
              variant={mode === "unit" ? "primary" : "secondary"}
              disabled={forceSizes.length === 0 || openSection === "hierarchy" || isRecruiting}
              onClick={confirmForce}>
              {mode === "unit" ? "Recruit" : "Add to Command"}
            </Button>
            {mode === "command" ? (
              <Button variant="primary" disabled={hierarchyForces.length === 0 || isRecruiting} onClick={confirmCommand}>
                Recruit Command
              </Button>
            ) : null}
          </>
        }>
        {recruitmentError != null ? <Alert variant="danger">{recruitmentError.message}</Alert> : null}
        <div className="overflow-y-auto" style={{ height: CONTENT_HEIGHT }}>
          <div ref={sectionsRef} tabIndex={-1} className="flex h-full flex-col outline-none [&>section+section]:border-t-0">
            <CollapsibleSection
              title="Recruitment Options"
              isOpen={openSection === "recruitment-options"}
              onToggle={() => toggleSection("recruitment-options")}
              fillHeight>
              <RecruitmentOptionsPanel
                templates={templates}
                templatesMessage={templatesMessage}
                filter={filter}
                onFilterChange={setFilter}
                selectedTemplateId={selectedTemplateId}
                onSelect={selectTemplate}
                forceSizes={forceSizes}
                troops={troops}
                onTroopsChange={setChosenTroops}
                sizingError={sizingError}
                isLoadingSizes={selectedOrganisationCode != null && organisations.isLoading}
                sizingHint={sizingHint}
              />
            </CollapsibleSection>
            <CollapsibleSection title="Logistics" isOpen={openSection === "logistics"} onToggle={() => toggleSection("logistics")} fillHeight>
              <p className="p-4 text-center text-sm text-slate-500">Nothing to show here yet.</p>
            </CollapsibleSection>
            {mode === "command" ? (
              <CollapsibleSection title="Hierarchy" isOpen={openSection === "hierarchy"} onToggle={() => toggleSection("hierarchy")} fillHeight>
                <HierarchyPanel
                  forces={hierarchyForces}
                  onRemoveForce={removeForce}
                  isLocked={isRecruiting}
                  collapse={collapse}
                  onCollapseChange={setCollapse}
                />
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
