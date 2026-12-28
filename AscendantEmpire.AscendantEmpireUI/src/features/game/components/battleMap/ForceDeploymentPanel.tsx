import type { CSSProperties } from "react";
import { Button } from "@/components/ui";
import type { BattleDeploymentArea, UndeployedUnit } from "@/features/game/api/playerBattleMapApi";
import ObservedForce from "@/features/map/components/ObservedForce";

const PICTURE_SIZE_PX = 50;

export interface ForceDeploymentPanelProps {
  area: BattleDeploymentArea;
  /** Everyone waiting to be deployed. Only those for the area are listed. */
  units: readonly UndeployedUnit[];
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;
  /** Asks to divide a Command into groups, or regroup one already divided. */
  onSplitCommand: (commandId: number) => void;
  className?: string;
  style?: CSSProperties;
}

/** The player's Forces waiting to be deployed in one area of the battle map, or nothing when there are none. Each group of a Command is one entry. */
export default function ForceDeploymentPanel({
  area,
  units,
  unitImageSrcByUnitTemplateId,
  unitNameByUnitTemplateId,
  onSplitCommand,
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
        {[...groupByForce(areaUnits)].map(([key, forceUnits]) => {
          const largest = forceUnits.reduce((best, unit) => (troopsOf(unit) > troopsOf(best) ? unit : best));
          const { commandId } = largest;
          const isGroup = forceUnits.length > 1;
          const name = isGroup ? (largest.commandName ?? "Command") : (unitNameByUnitTemplateId?.get(largest.unitTemplateId) ?? "Unit");
          const canSplit = commandId != null && areaUnits.filter((unit) => unit.commandId === commandId).length > 1;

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
                  unitInstanceCount={forceUnits.length}
                  unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
                  hasFallbackImage
                />
              </div>
              <div>
                <div>{name}</div>
                {isGroup && <div>{forceUnits.length} units</div>}
                <div>{total(forceUnits, troopsOf)} troops</div>
                {canSplit && (
                  <Button variant="outline-secondary" aria-label={`Split ${largest.commandName ?? "Command"}`} onClick={() => onSplitCommand(commandId)}>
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

/** Lone Units by themselves, and the Units of a Command by the group they are in. */
function groupByForce(units: readonly UndeployedUnit[]): ReadonlyMap<string, UndeployedUnit[]> {
  const unitsByForce = new Map<string, UndeployedUnit[]>();

  for (const unit of units) {
    const key = unit.commandId == null ? `unit-${unit.id}` : `command-${unit.commandId}-${unit.battleGroupNumber}`;
    unitsByForce.set(key, [...(unitsByForce.get(key) ?? []), unit]);
  }

  return unitsByForce;
}

function troopsOf(unit: UndeployedUnit): number {
  return unit.healthyTroops + unit.injuredTroops;
}

function total(units: readonly UndeployedUnit[], amountOf: (unit: UndeployedUnit) => number): number {
  return units.reduce((sum, unit) => sum + amountOf(unit), 0);
}
