import type { SettlementBuildingType } from "@/features/settlements/api/settlementBuildingsApi";

export interface BuildingDetailsProps {
  /** Null while nothing is selected. */
  building: SettlementBuildingType | null;
}

/** Rounded down, so a building never reads as finished or undamaged before it is. */
function formatPoints(points: number): string {
  return Math.floor(points).toLocaleString("en-US");
}

function formatLimit(count: number, limit: number | null): string {
  return `${count.toLocaleString("en-US")} / ${limit == null ? "No limit" : limit.toLocaleString("en-US")}`;
}

/** The Buildings page's focus area: the selected building type, and the build points and health of each one in the settlement. */
export default function BuildingDetails({ building }: BuildingDetailsProps) {
  if (building == null) {
    return <p className="text-sm text-slate-500">Select a building to see its details.</p>;
  }

  return (
    <div className="flex flex-col gap-2 text-sm text-slate-700">
      <h3 className="text-base font-semibold text-slate-800">{building.name}</h3>
      {building.description ? <p>{building.description}</p> : null}
      <dl className="grid grid-cols-[1fr_auto] gap-x-2 gap-y-1">
        <Detail label="Footprint" value={building.footprint.toLocaleString("en-US")} />
        <Detail label="In settlement" value={formatLimit(building.numberInSettlement, building.maxNumberInSettlement)} />
        <Detail label="In empire" value={formatLimit(building.numberInGame, building.maxNumberInGame)} />
        <Detail label="Upgrade exists" value={building.doesAnUpgradeExist ? "Yes" : "No"} />
      </dl>
      <ul className="flex flex-col gap-2" aria-label={`${building.name} buildings`}>
        {building.instances.map((instance, index) => (
          <li key={instance.id} className="rounded border border-slate-200 p-2">
            <div className="font-medium text-slate-800">
              {building.name} {index + 1}
            </div>
            <dl className="grid grid-cols-[1fr_auto] gap-x-2">
              <Detail label="Build points" value={`${formatPoints(instance.currentBuildPoints)} / ${formatPoints(building.maxBuildPoints)}`} />
              <Detail label="Health" value={`${formatPoints(instance.currentHitPoints)} / ${formatPoints(building.maxHitPoints)}`} />
            </dl>
          </li>
        ))}
      </ul>
    </div>
  );
}

function Detail({ label, value }: { label: string; value: string }) {
  return (
    <>
      <dt className="text-slate-500">{label}</dt>
      <dd className="text-right">{value}</dd>
    </>
  );
}
