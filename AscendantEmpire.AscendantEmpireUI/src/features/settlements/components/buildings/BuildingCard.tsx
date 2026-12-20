import { useId } from "react";
import { LuArrowUpToLine } from "react-icons/lu";

import { Tooltip } from "@/components/ui";
import type { SettlementBuildingType } from "@/features/settlements/api/settlementBuildingsApi";

export interface BuildingCardProps {
  building: SettlementBuildingType;
  isSelected: boolean;
  onSelect: () => void;
}

/** One building type in the Buildings page's grid: its image on the left, and at the top its name, how many stand and whether it can be upgraded. */
export default function BuildingCard({ building, isSelected, onSelect }: BuildingCardProps) {
  const summaryId = useId();

  return (
    <button
      type="button"
      aria-label={building.name}
      aria-describedby={summaryId}
      aria-pressed={isSelected}
      className={[
        "flex h-20 w-full items-start gap-3 rounded-md border p-2 text-left hover:bg-slate-100",
        isSelected ? "border-slate-700 bg-slate-100 ring-1 ring-slate-700" : "border-slate-200 bg-slate-50",
      ].join(" ")}
      onClick={onSelect}>
      <img src={building.imagePath} alt="" aria-hidden className="h-full w-16 shrink-0 object-contain" draggable={false} />
      <span className="flex min-w-0 flex-1 items-start gap-2 text-sm text-slate-900">
        <span className="min-w-0 font-medium">{building.name}</span>
        <span id={summaryId} className="flex shrink-0 items-center gap-2">
          <BuildingCount building={building} />
          <UpgradeIcon doesAnUpgradeExist={building.doesAnUpgradeExist} />
        </span>
      </span>
    </button>
  );
}

/** How many stand in the settlement against the limit that applies: the empire's in gold where there is one, otherwise the settlement's, or `*` for neither. */
function BuildingCount({ building }: { building: SettlementBuildingType }) {
  const { numberInSettlement, maxNumberInSettlement, numberInGame, maxNumberInGame } = building;
  const limit = maxNumberInGame ?? maxNumberInSettlement;
  const tooltip = [
    `In settlement: ${numberInSettlement.toLocaleString("en-US")} (limit: ${maxNumberInSettlement?.toLocaleString("en-US") ?? "none"})`,
    `In empire: ${numberInGame.toLocaleString("en-US")} (limit: ${maxNumberInGame?.toLocaleString("en-US") ?? "none"})`,
  ].join("\n");

  return (
    <Tooltip content={tooltip}>
      <span data-testid="building-count">
        {numberInSettlement.toLocaleString("en-US")} /{" "}
        <span className={maxNumberInGame != null ? "text-amber-600" : undefined}>{limit?.toLocaleString("en-US") ?? "*"}</span>
      </span>
    </Tooltip>
  );
}

function UpgradeIcon({ doesAnUpgradeExist }: { doesAnUpgradeExist: boolean }) {
  const label = doesAnUpgradeExist ? "Upgrade available" : "No upgrade available";

  return (
    <Tooltip content={label}>
      <LuArrowUpToLine role="img" aria-label={label} size={16} className={doesAnUpgradeExist ? "text-yellow-500" : "text-slate-300"} />
    </Tooltip>
  );
}
