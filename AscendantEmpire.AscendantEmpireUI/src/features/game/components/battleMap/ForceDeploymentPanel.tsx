import type { CSSProperties } from "react";
import { Button } from "@/components/ui";
import type { BattleDeploymentArea, UndeployedUnit } from "@/features/game/api/playerBattleMapApi";
import ObservedForce from "@/features/map/components/ObservedForce";
import { waitingForceKey } from "./waitingForces";

const PICTURE_SIZE_PX = 50;

export interface ForceDeploymentPanelProps {
  area: BattleDeploymentArea;
  /** Everyone waiting to be deployed. Only those for the area are listed. */
  units: readonly UndeployedUnit[];
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;
  /** The Forces with something to divide, by `waitingForceKey`. */
  splittableForceKeys: ReadonlySet<string>;
  /** Asks to divide a Force into groups, or regroup one already divided. */
  onSplitForce: (forceKey: string) => void;
  className?: string;
  style?: CSSProperties;
}

/** The player's Forces waiting to be deployed in one area of the battle map, or nothing when there are none. Each group of a divided Force is one entry. */
export default function ForceDeploymentPanel({
  area,
  units,
  unitImageSrcByUnitTemplateId,
  unitNameByUnitTemplateId,
  splittableForceKeys,
  onSplitForce,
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
        {[...groupByBattleGroup(areaUnits)].map(([key, forceUnits]) => {
          const largest = forceUnits.reduce((best, unit) => (troopsOf(unit) > troopsOf(best) ? unit : best));
          const forceKey = waitingForceKey(largest);
          const unitCount = new Set(forceUnits.map((unit) => unit.unitInstanceId)).size;
          const isGroup = unitCount > 1;
          const unitName = unitNameByUnitTemplateId?.get(largest.unitTemplateId) ?? "Unit";
          const commandName = largest.commandName ?? "Command";

          return (
            <li key={key} className="flex items-center gap-2">
              <div className="relative shrink-0" style={{ width: PICTURE_SIZE_PX, height: PICTURE_SIZE_PX }}>
                <ObservedForce
                  force={{
                    unitTemplateId: largest.unitTemplateId,
                    healthyTroops: total(forceUnits, (unit) => unit.healthyTroops),
                    injuredTroops: total(forceUnits, (unit) => unit.injuredTroops),
                    initialStrength: total(forceUnits, (unit) => unit.initialStrength),
                  }}
                  unitInstanceCount={unitCount}
                  unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
                  hasFallbackImage
                />
              </div>
              <div>
                <div>{isGroup ? commandName : unitName}</div>
                {isGroup && <div>{unitCount} units</div>}
                <div>{total(forceUnits, troopsOf)} troops</div>
                {splittableForceKeys.has(forceKey) && (
                  <Button
                    variant="outline-secondary"
                    aria-label={`Split ${largest.commandId == null ? unitName : commandName}`}
                    onClick={() => onSplitForce(forceKey)}>
                    Split
                  </Button>
                )}
              </div>
            </li>
          );
        })}
      </ul>
    </section>
  );
}

/** The Units and pieces by the group of their Force they are in. */
function groupByBattleGroup(units: readonly UndeployedUnit[]): ReadonlyMap<string, UndeployedUnit[]> {
  const unitsByGroup = new Map<string, UndeployedUnit[]>();

  for (const unit of units) {
    const key = `${waitingForceKey(unit)}-${unit.battleGroupNumber}`;
    unitsByGroup.set(key, [...(unitsByGroup.get(key) ?? []), unit]);
  }

  return unitsByGroup;
}

function troopsOf(unit: UndeployedUnit): number {
  return unit.healthyTroops + unit.injuredTroops;
}

function total(units: readonly UndeployedUnit[], amountOf: (unit: UndeployedUnit) => number): number {
  return units.reduce((sum, unit) => sum + amountOf(unit), 0);
}
