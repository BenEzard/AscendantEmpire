import { useState } from "react";

import { CollapsibleSection, ProgressBar } from "@/components/ui";
import { useSettlementBuildingsQuery } from "@/features/settlements/hooks/useSettlementBuildings";

import BuildingCard from "./BuildingCard";
import BuildingDetails from "./BuildingDetails";

const FOOTPRINT_BAR_WIDTH_PX = 240;

export interface BuildingsPageProps {
  gameId: number | undefined;
  playerId: number | undefined;
  settlementId: number | null;
}

/**
 * The Settlement Manager's Buildings page: the settlement's footprint at the top, then a card for each building type standing in it beside the details of the
 * selected one.
 */
export default function BuildingsPage({ gameId, playerId, settlementId }: BuildingsPageProps) {
  const enabled = gameId != null && playerId != null && settlementId != null;
  const { data, isError } = useSettlementBuildingsQuery(gameId, playerId, settlementId, enabled);

  // Kept with the settlement it was made in, so another settlement with the same building opens with nothing selected.
  const [selection, setSelection] = useState<{ settlementId: number | null; buildingId: number } | null>(null);

  if (!enabled) {
    return <PageMessage>No settlement is selected.</PageMessage>;
  }

  if (isError) {
    return <PageMessage>The settlement's buildings could not be loaded.</PageMessage>;
  }

  if (data == null) {
    return <PageMessage>Loading buildings…</PageMessage>;
  }

  const selectedBuildingId = selection?.settlementId === settlementId ? selection.buildingId : null;
  const selectedBuilding = data.buildings.find((building) => building.buildingId === selectedBuildingId) ?? null;

  return (
    <div className="flex h-full flex-col gap-3 overflow-auto">
      <section aria-label="Summary" className="flex items-center gap-3 rounded border border-slate-200 p-3 text-sm text-slate-700">
        <span className="font-semibold text-slate-800">Footprint</span>
        <ProgressBar totalDisplayWidth={FOOTPRINT_BAR_WIDTH_PX} completedAmount={data.currentFootprint} totalAmount={data.maxFootprint} />
        <span>
          {data.currentFootprint.toLocaleString("en-US")} / {data.maxFootprint.toLocaleString("en-US")}
        </span>
      </section>
      <CollapsibleSection title="Settlement Buildings">
        {data.buildings.length === 0 ? (
          <p className="p-4 text-center text-sm text-slate-500">This settlement has no buildings.</p>
        ) : (
          <div className="grid grid-cols-4 gap-3">
            <div className="col-span-3 grid grid-cols-3 content-start gap-2">
              {data.buildings.map((building) => (
                <BuildingCard
                  key={building.buildingId}
                  name={building.name}
                  imagePath={building.imagePath}
                  isSelected={building.buildingId === selectedBuildingId}
                  onSelect={() => setSelection({ settlementId, buildingId: building.buildingId })}
                />
              ))}
            </div>
            <aside aria-label="Selected building" className="border-l border-slate-200 pl-3">
              <BuildingDetails building={selectedBuilding} />
            </aside>
          </div>
        )}
      </CollapsibleSection>
    </div>
  );
}

function PageMessage({ children }: { children: string }) {
  return <div className="flex h-full items-center justify-center text-sm text-slate-400">{children}</div>;
}
