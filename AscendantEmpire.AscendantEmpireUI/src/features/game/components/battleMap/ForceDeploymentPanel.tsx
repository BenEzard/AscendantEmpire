import type { CSSProperties } from "react";
import type { BattleDeploymentArea, UndeployedUnit } from "@/features/game/api/playerBattleMapApi";
import ObservedForce from "@/features/map/components/ObservedForce";

const PICTURE_SIZE_PX = 50;

export interface ForceDeploymentPanelProps {
  area: BattleDeploymentArea;
  /** Everyone waiting to be deployed. Only those for the area are listed. */
  units: readonly UndeployedUnit[];
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;
  className?: string;
  style?: CSSProperties;
}

/** The player's Forces waiting to be deployed in one area of the battle map, or nothing when there are none. */
export default function ForceDeploymentPanel({
  area,
  units,
  unitImageSrcByUnitTemplateId,
  unitNameByUnitTemplateId,
  className = "",
  style,
}: ForceDeploymentPanelProps) {
  const areaUnits = units.filter((unit) => unit.deploymentArea === area);

  if (areaUnits.length === 0) {
    return null;
  }

  return (
    <section aria-label={`${area} deployment`} className={`rounded border border-slate-200 bg-white p-2 text-sm text-slate-800 ${className}`} style={style}>
      <span className="font-semibold">{area} deployment</span>
      <ul className="m-0 mt-2 flex list-none flex-wrap gap-2 p-0">
        {areaUnits.map((unit) => (
          <li key={unit.id} className="flex items-center gap-2">
            <div className="relative shrink-0" style={{ width: PICTURE_SIZE_PX, height: PICTURE_SIZE_PX }}>
              <ObservedForce force={unit} unitInstanceCount={1} unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId} hasFallbackImage />
            </div>
            <div>
              <div>{unitNameByUnitTemplateId?.get(unit.unitTemplateId) ?? "Unit"}</div>
              <div>{unit.healthyTroops + unit.injuredTroops} troops</div>
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}
