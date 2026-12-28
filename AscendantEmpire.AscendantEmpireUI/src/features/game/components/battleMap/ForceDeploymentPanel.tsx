import type { CSSProperties } from "react";
import { GiSplitArrows } from "react-icons/gi";
import { Button, Tooltip } from "@/components/ui";
import type { BattleDeploymentArea, UndeployedUnit } from "@/features/game/api/playerBattleMapApi";
import ObservedForce from "@/features/map/components/ObservedForce";
import { waitingForceKey } from "./waitingForces";

const PICTURE_SIZE_PX = 50;

export interface ForceDeploymentPanelProps {
  area: BattleDeploymentArea;
  /** The player's own ruler, title first, which heads the panel. Undefined until it is known. */
  ruler: string | undefined;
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

/** The player's Forces waiting to be deployed in one area of the battle map, or nothing when there are none. Each Force has a border, with one entry for each group it is divided into. */
export default function ForceDeploymentPanel({
  area,
  ruler,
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

  const unitNameOf = (unit: UndeployedUnit) => unitNameByUnitTemplateId?.get(unit.unitTemplateId) ?? "Unit";

  return (
    <section aria-label={`${area} deployment`} className={`rounded border border-slate-200 bg-white p-2 text-sm text-slate-800 ${className}`} style={style}>
      <span className="font-semibold">{ruler}</span>
      <div className="mt-2 flex flex-wrap gap-2">
        {[...groupUnits(areaUnits, waitingForceKey)].map(([forceKey, forceUnits]) => {
          const [firstUnit] = forceUnits;
          const commandName = firstUnit.commandName ?? "Command";
          const forceName = firstUnit.commandId == null ? unitNameOf(firstUnit) : commandName;
          const splitLabel = `Split ${forceName}`;

          return (
            <div key={forceKey} role="group" aria-label={forceName} className="flex flex-col items-start gap-2 rounded border border-slate-300 p-1">
              {splittableForceKeys.has(forceKey) && (
                <Tooltip content={splitLabel}>
                  <Button variant="outline-secondary" className="px-2 py-1" aria-label={splitLabel} onClick={() => onSplitForce(forceKey)}>
                    <GiSplitArrows aria-hidden />
                  </Button>
                </Tooltip>
              )}
              <ul className="m-0 flex list-none flex-wrap gap-2 p-0">
                {[...groupUnits(forceUnits, (unit) => String(unit.battleGroupNumber))].map(([groupKey, groupedUnits]) => {
                  const largest = groupedUnits.reduce((best, unit) => (troopsOf(unit) > troopsOf(best) ? unit : best));
                  const unitCount = new Set(groupedUnits.map((unit) => unit.unitInstanceId)).size;
                  const healthyTroops = total(groupedUnits, (unit) => unit.healthyTroops);

                  return (
                    <li key={groupKey} className="flex items-center gap-2">
                      <div className="relative shrink-0" style={{ width: PICTURE_SIZE_PX, height: PICTURE_SIZE_PX }}>
                        <ObservedForce
                          force={{
                            unitTemplateId: largest.unitTemplateId,
                            healthyTroops,
                            injuredTroops: total(groupedUnits, (unit) => unit.injuredTroops),
                            initialStrength: total(groupedUnits, (unit) => unit.initialStrength),
                          }}
                          unitInstanceCount={unitCount}
                          unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
                          hasFallbackImage
                        />
                      </div>
                      <span>
                        {unitCount > 1 ? commandName : unitNameOf(largest)} ({healthyTroops})
                      </span>
                    </li>
                  );
                })}
              </ul>
            </div>
          );
        })}
      </div>
    </section>
  );
}

function groupUnits(units: readonly UndeployedUnit[], keyOf: (unit: UndeployedUnit) => string): ReadonlyMap<string, UndeployedUnit[]> {
  const unitsByKey = new Map<string, UndeployedUnit[]>();

  for (const unit of units) {
    const key = keyOf(unit);
    unitsByKey.set(key, [...(unitsByKey.get(key) ?? []), unit]);
  }

  return unitsByKey;
}

function troopsOf(unit: UndeployedUnit): number {
  return unit.healthyTroops + unit.injuredTroops;
}

function total(units: readonly UndeployedUnit[], amountOf: (unit: UndeployedUnit) => number): number {
  return units.reduce((sum, unit) => sum + amountOf(unit), 0);
}
