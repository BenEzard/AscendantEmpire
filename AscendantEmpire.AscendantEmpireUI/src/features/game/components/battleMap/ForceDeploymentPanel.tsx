import { GiSplitArrows } from "react-icons/gi";
import { Button, Tooltip } from "@/components/ui";
import type { BattleDeploymentArea, UndeployedUnit } from "@/features/game/api/playerBattleMapApi";
import ObservedForce from "@/features/map/components/ObservedForce";
import { waitingForceKey } from "./waitingForces";

const PICTURE_SIZE_PX = 50;

const AREAS: readonly BattleDeploymentArea[] = ["North", "East", "South", "West", "Centre"];

export interface ForceDeploymentPanelProps {
  /** The player's own ruler, title first, which heads the panel. Undefined until it is known. */
  ruler: string | undefined;
  /** Everyone waiting to be deployed. */
  units: readonly UndeployedUnit[];
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;
  /** The Forces with something to divide, by `waitingForceKey`. */
  splittableForceKeys: ReadonlySet<string>;
  /** Asks to divide a Force into groups, or regroup one already divided. */
  onSplitForce: (forceKey: string) => void;
  /** Whether the entries can be dragged onto the map now. */
  canDrag: boolean;
  /** Called with everything in the entry picked up, which is deployed together. */
  onDragStart: (units: readonly UndeployedUnit[]) => void;
  /** Called when a drag ends, wherever it was dropped. */
  onDragEnd: () => void;
  /** Called when an entry is clicked, to show where it can be dropped. */
  onShowArea: (area: BattleDeploymentArea) => void;
}

/** The player's Forces waiting to be deployed, with a section for each area of the battle map that has any. */
export default function ForceDeploymentPanel({ ruler, ...sectionProps }: ForceDeploymentPanelProps) {
  return (
    <div className="flex flex-col gap-3 p-2 text-sm text-slate-800">
      <div className="font-semibold">{ruler}</div>
      {AREAS.map((area) => (
        <AreaSection key={area} area={area} {...sectionProps} />
      ))}
    </div>
  );
}

interface AreaSectionProps extends Omit<ForceDeploymentPanelProps, "ruler"> {
  area: BattleDeploymentArea;
}

/** One area's Forces, or nothing when there are none. Each Force has a border, with one entry to drag onto the map for each group it is divided into. */
function AreaSection({
  area,
  units,
  unitImageSrcByUnitTemplateId,
  unitNameByUnitTemplateId,
  splittableForceKeys,
  onSplitForce,
  canDrag,
  onDragStart,
  onDragEnd,
  onShowArea,
}: AreaSectionProps) {
  const areaUnits = units.filter((unit) => unit.deploymentArea === area);

  if (areaUnits.length === 0) {
    return null;
  }

  const entryCount = new Set(areaUnits.map((unit) => `${waitingForceKey(unit)}/${unit.battleGroupNumber}`)).size;

  const unitNameOf = (unit: UndeployedUnit) => unitNameByUnitTemplateId?.get(unit.unitTemplateId) ?? "Unit";

  return (
    <section data-deployment-area={area} aria-label={`${area} deployment`}>
      <div>
        {area}: {entryCount} to deploy.
      </div>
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
              <ul className="m-0 flex list-none flex-col divide-y divide-slate-300 p-0">
                {[...groupUnits(forceUnits, (unit) => String(unit.battleGroupNumber))].map(([groupKey, groupedUnits]) => {
                  const largest = groupedUnits.reduce((best, unit) => (troopsOf(unit) > troopsOf(best) ? unit : best));
                  const unitCount = new Set(groupedUnits.map((unit) => unit.unitInstanceId)).size;
                  const healthyTroops = total(groupedUnits, (unit) => unit.healthyTroops);

                  return (
                    <li
                      key={groupKey}
                      className={`flex items-center gap-2 px-1 py-2 ${canDrag ? "cursor-grab hover:bg-sky-100" : ""}`}
                      draggable={canDrag}
                      onClick={() => onShowArea(area)}
                      onDragStart={(event) => {
                        // Firefox drags nothing without data.
                        event.dataTransfer.setData("text/plain", groupKey);
                        event.dataTransfer.effectAllowed = "move";
                        onDragStart(groupedUnits);
                      }}
                      onDragEnd={onDragEnd}>
                      {/* No pointer events, or the browser would drag the picture alone. */}
                      <div className="pointer-events-none relative shrink-0" style={{ width: PICTURE_SIZE_PX, height: PICTURE_SIZE_PX }}>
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
