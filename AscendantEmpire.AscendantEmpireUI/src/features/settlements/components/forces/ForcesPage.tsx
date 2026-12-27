import { useState } from "react";

import { CollapsibleSection } from "@/components/ui";

import CreateForcesDialog, { type CreateForcesMode } from "./CreateForcesDialog";

export interface ForcesPageProps {
  gameId: number | undefined;
  playerId: number | undefined;
  /** Null while no settlement is open. */
  settlementId: number | null;
  /** Called once a Unit or Command has been recruited, with a message to tell the player so. */
  onUnitRecruited: (message: string) => void;
}

type ForcesSection = "defenders" | "recruitment";

/**
 * The Settlement Manager's Forces page: the forces defending the settlement, then the recruitment of more.
 *
 * Only one section is open at a time: opening one folds the other away. Recruitment starts open.
 */
export default function ForcesPage({ gameId, playerId, settlementId, onUnitRecruited }: ForcesPageProps) {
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
          <TileButton label="Recruit Unit" iconFileName="bowman.svg" onClick={() => setCreateMode("unit")} />
          <TileButton label="Recruit Command" iconFileName="caesar.svg" onClick={() => setCreateMode("command")} />
        </div>
      </CollapsibleSection>
      <CreateForcesDialog
        mode={createMode}
        gameId={gameId}
        playerId={playerId}
        settlementId={settlementId}
        onClose={() => setCreateMode(null)}
        onUnitRecruited={onUnitRecruited}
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
