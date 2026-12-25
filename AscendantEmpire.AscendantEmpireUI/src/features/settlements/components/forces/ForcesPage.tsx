import { useState } from "react";

import { CollapsibleSection } from "@/components/ui";

import CreateForcesDialog, { type CreateForcesMode } from "./CreateForcesDialog";
import type { RecruitForceOrder } from "./unitTemplates";

export interface ForcesPageProps {
  gameId: number | undefined;
  playerId: number | undefined;
  /** Called with a Force the player has asked to recruit. Nothing supplies it until there is an endpoint to send the order to. */
  onRecruitForce?: (order: RecruitForceOrder) => void;
}

type ForcesSection = "defenders" | "recruitment";

/**
 * The Settlement Manager's Forces page: the forces defending the settlement, then the recruitment of more.
 *
 * Only one section is open at a time: opening one folds the other away. Recruitment starts open.
 */
export default function ForcesPage({ gameId, playerId, onRecruitForce }: ForcesPageProps) {
  const [openSection, setOpenSection] = useState<ForcesSection | null>("recruitment");
  const [createMode, setCreateMode] = useState<CreateForcesMode | null>(null);

  function toggleSection(section: ForcesSection) {
    setOpenSection((open) => (open === section ? null : section));
  }

  return (
    <div className="flex h-full flex-col overflow-auto [&>section+section]:border-t-0">
      <CollapsibleSection title="Defenders" isOpen={openSection === "defenders"} onToggle={() => toggleSection("defenders")}>
        <p className="p-4 text-center text-sm text-slate-500">Nothing to show here yet.</p>
      </CollapsibleSection>
      <CollapsibleSection title="Recruitment" isOpen={openSection === "recruitment"} onToggle={() => toggleSection("recruitment")}>
        <div className="flex flex-wrap gap-3">
          <TileButton label="Recruit Force" iconFileName="bowman.svg" onClick={() => setCreateMode("force")} />
          <TileButton label="Recruit Command" iconFileName="caesar.svg" onClick={() => setCreateMode("command")} />
        </div>
      </CollapsibleSection>
      <CreateForcesDialog
        mode={createMode}
        gameId={gameId}
        playerId={playerId}
        onClose={() => setCreateMode(null)}
        onRecruitForce={(order) => onRecruitForce?.(order)}
      />
    </div>
  );
}

function TileButton({ label, iconFileName, onClick }: { label: string; iconFileName: string; onClick: () => void }) {
  return (
    <button
      type="button"
      className="flex h-32 w-32 flex-col items-center justify-center gap-2 rounded border border-slate-300 bg-white p-2 text-center text-sm font-semibold text-slate-800 hover:bg-slate-100 focus:outline-none focus-visible:ring-2 focus-visible:ring-slate-400"
      onClick={onClick}>
      <img src={`/resources/other/${iconFileName}`} alt="" aria-hidden className="h-14 w-14" />
      {label}
    </button>
  );
}
