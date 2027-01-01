import { useMemo, useRef, useState, type KeyboardEvent } from "react";

import { Alert, Button, CollapsibleSection, ConfirmDialog, Modal } from "@/components/ui";
import { useForceOrganisationsQuery } from "@/features/settlements/hooks/useForceOrganisations";
import { useRanksInUseQuery } from "@/features/settlements/hooks/useRanksInUse";
import { useRecruitCommandMutation } from "@/features/settlements/hooks/useRecruitCommand";
import { useUnlockedUnitTemplatesQuery } from "@/features/settlements/hooks/useUnlockedUnitTemplates";

import HierarchyPanel from "./HierarchyPanel";
import RecruitmentOptionsPanel from "./RecruitmentOptionsPanel";
import { NO_RANKS, countTroops, roomFor, troopLimitFor, type RanksInUse } from "./commandTroopLimit";
import { defaultForceSize, legalForceSizes, smallestForceSize } from "./forceOrganisation";
import { INITIAL_COLLAPSE_STATE, type HierarchyForce } from "./hierarchyTree";
import { canLeadTogether } from "./officerChain";
import { NO_UNIT_TEMPLATE_FILTER, type UnlockedUnitTemplate } from "./unitTemplates";

type CreateForcesSection = "recruitment-options" | "logistics" | "hierarchy";

export interface CreateForcesDialogProps {
  open: boolean;
  gameId: number | undefined;
  playerId: number | undefined;
  /** The settlement recruiting. Null while none is open. */
  settlementId: number | null;
  onClose: () => void;
  /** Called once a Command has been recruited, with a message to tell the player so. */
  onUnitRecruited: (message: string) => void;
}

/** Wider than Modal's `xl` preset, which the Settlement Manager this opens over uses. */
const DIALOG_WIDTH_PX = 1400;

/** Taller than the Settlement Manager's content, but never past the viewport. */
const CONTENT_HEIGHT = "min(640px, calc(100vh - 11rem))";

const NO_TEMPLATES: readonly UnlockedUnitTemplate[] = [];

/** Recruits a Command in a settlement, opened over the Settlement Manager. */
export default function CreateForcesDialog({ open, ...props }: CreateForcesDialogProps) {
  return open ? <OpenCreateForcesDialog {...props} /> : null;
}

/**
 * The dialog while open: Recruitment Options, Logistics, and the Command's Hierarchy.
 *
 * Recruit sends the Units added to the Command. Until one is, it sends the selected unit, so that recruiting a single Unit needs no other step.
 *
 * Only one section is open at a time. Mounted afresh with each opening, so the dialog always starts on Recruitment Options.
 *
 * Keys pressed in it stop here, so Escape closes only this dialog and the Settlement Manager's page shortcuts stay quiet beneath it.
 */
function OpenCreateForcesDialog({ gameId, playerId, settlementId, onClose, onUnitRecruited }: Omit<CreateForcesDialogProps, "open">) {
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

  const ranksQuery = useRanksInUseQuery(gameId, playerId);
  const ranks = ranksQuery.data ?? NO_RANKS;

  const recruitment = useRecruitCommandMutation(gameId, playerId, ({ forceName }, { units }) => {
    onUnitRecruited(`${forceName} recruited with ${units.reduce((total, unit) => total + unit.troops, 0).toLocaleString()} troops.`);
  });

  const isRecruiting = recruitment.isPending;

  const selectedTemplate = templates.find((template) => template.id === selectedTemplateId) ?? null;
  const selectedOrganisationCode = selectedTemplate?.organisationCode ?? null;
  const organisation = selectedOrganisationCode == null ? undefined : organisations.data?.get(selectedOrganisationCode);
  const room = selectedTemplate == null || organisation == null || ranksQuery.data == null ? 0 : roomFor(selectedTemplate, organisation, hierarchyForces, ranks);
  const needsHigherRank =
    selectedTemplate != null && organisation != null && !canLeadTogether([...hierarchyForces, { template: selectedTemplate, organisation }], ranks);
  const forceSizes = useMemo(() => (organisation == null ? [] : legalForceSizes(organisation, room)), [organisation, room]);
  const wantedTroops = chosenTroops ?? (organisation == null ? 0 : defaultForceSize(organisation));
  // The room shrinks as Units are added, so what was wanted may no longer fit.
  const troops = forceSizes.filter((size) => size <= wantedTroops).at(-1) ?? forceSizes[0] ?? 0;

  const selectedForce: HierarchyForce | null =
    selectedTemplate == null || organisation == null || forceSizes.length === 0 ? null : { id: nextForceId, template: selectedTemplate, organisation, troops };
  const canUseSelected = selectedForce != null && !needsHigherRank && openSection !== "hierarchy" && !isRecruiting;
  const forcesToRecruit = hierarchyForces.length === 0 && selectedForce != null ? [selectedForce] : hierarchyForces;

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
      ? "No other size fits within the troops your highest officer rank can lead. Unlocking a higher rank makes room for more."
      : undefined;

  let sizingError: string | null = null;

  if (organisations.isError || ranksQuery.isError) {
    sizingError = "Your military organisation could not be loaded.";
  } else if (selectedTemplate != null && organisation == null && (selectedOrganisationCode == null || organisations.data != null)) {
    sizingError = "This unit has no military organisation.";
  } else if (organisation != null && ranksQuery.data != null && forceSizes.length === 0) {
    const smallestSize = smallestForceSize(organisation);

    sizingError =
      hierarchyForces.length === 0 || smallestSize == null
        ? "This unit's smallest formation is larger than your officers can lead. Make it smaller in your Military Organisation."
        : `This Command has room for ${room} more ${room === 1 ? "troop" : "troops"}, and this unit needs at least ${smallestSize}.`;
  } else if (needsHigherRank) {
    sizingError = "Your officers can each lead only one type of unit. Recruit this one as a Command of its own, or unlock a higher rank.";
  }

  function selectTemplate(template: UnlockedUnitTemplate) {
    if (template.id === selectedTemplateId) {
      return;
    }

    setSelectedTemplateId(template.id);
    setChosenTroops(null);

    if (hierarchyForces.length === 0) {
      clearRefusal();
    }
  }

  function addToCommand() {
    if (selectedForce == null) {
      return;
    }

    setHierarchyForces((forces) => [...forces, selectedForce]);
    setNextForceId(nextForceId + 1);
    clearRefusal();
    setOpenSection("hierarchy");
    keepFocusInDialog();
  }

  function recruit() {
    if (settlementId == null) {
      return;
    }

    const units = forcesToRecruit.map((force) => ({ unitTemplateId: force.template.id, troops: force.troops }));
    recruitment.mutate({ settlementId, units }, { onSuccess: onClose });
    keepFocusInDialog();
  }

  function removeForce(forceId: number) {
    setHierarchyForces((forces) => forces.filter((force) => force.id !== forceId));
    clearRefusal();
    keepFocusInDialog();
  }

  /** The refusal was about the Command as it was sent, so it goes once the Command changes. */
  function clearRefusal() {
    // Resetting a request still running would let it be sent twice.
    if (recruitment.isError) {
      recruitment.reset();
    }
  }

  function requestClose() {
    // Too late to discard a Command already sent, and closing would lose it if it is refused.
    if (isRecruiting) {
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
        title="Recruit"
        onClose={requestClose}
        width={DIALOG_WIDTH_PX}
        panelClassName="thick-border-modal"
        footer={
          <div className="flex w-full items-center gap-2">
            <span className="mr-auto text-sm text-slate-600">{describeTroops(forcesToRecruit, ranks)}</span>
            <Button variant="secondary" disabled={isRecruiting} onClick={requestClose}>
              Cancel
            </Button>
            {/* Off while Hierarchy is open, where the unit and size it would use are out of sight. */}
            <Button variant="secondary" disabled={!canUseSelected} onClick={addToCommand}>
              Add to Command
            </Button>
            <Button variant="primary" disabled={hierarchyForces.length === 0 ? !canUseSelected : isRecruiting} onClick={recruit}>
              Recruit
            </Button>
          </div>
        }>
        {recruitment.error != null ? <Alert variant="danger">{recruitment.error.message}</Alert> : null}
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
                isLoadingSizes={selectedOrganisationCode != null && (organisations.isLoading || ranksQuery.isLoading)}
                sizingHint={sizingHint}
              />
            </CollapsibleSection>
            <CollapsibleSection title="Logistics" isOpen={openSection === "logistics"} onToggle={() => toggleSection("logistics")} fillHeight>
              <p className="p-4 text-center text-sm text-slate-500">Nothing to show here yet.</p>
            </CollapsibleSection>
            <CollapsibleSection title="Hierarchy" isOpen={openSection === "hierarchy"} onToggle={() => toggleSection("hierarchy")} fillHeight>
              <HierarchyPanel
                forces={hierarchyForces}
                ranks={ranks}
                onRemoveForce={removeForce}
                isLocked={isRecruiting}
                collapse={collapse}
                onCollapseChange={setCollapse}
              />
            </CollapsibleSection>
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

/** The Command's troops against its limit, such as "30 / 44 troops (100 don't count)". Nothing while it would be empty. */
function describeTroops(forces: readonly HierarchyForce[], ranks: RanksInUse): string | null {
  if (forces.length === 0) {
    return null;
  }

  const limit = troopLimitFor(
    forces.map(({ template }) => template),
    ranks,
  );
  const counted = countTroops(forces);
  const exempt = forces.reduce((total, { troops }) => total + troops, 0) - counted;
  const total = limit == null ? counted.toLocaleString() : `${counted.toLocaleString()} / ${limit.toLocaleString()}`;

  return `${total} troops${exempt > 0 ? ` (${exempt.toLocaleString()} don't count)` : ""}`;
}
