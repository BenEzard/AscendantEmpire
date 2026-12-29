import Tooltip from "@/components/ui/Tooltip";
import type { OwnBattleMapUnit } from "@/features/game/api/playerBattleMapApi";
import { formatMovementPoints } from "@/features/game/util/formatMovementPoints";
import ObservedForce from "@/features/map/components/ObservedForce";

const MARKER_SIZE_PX = 50;

export interface BattleForceToolbarProps {
  /** Every Unit of the selected group. */
  units: readonly OwnBattleMapUnit[];
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;
}

/** The selected Force on a battle map: each of its Units with its troops and battle movement, strongest first. */
export default function BattleForceToolbar({ units, unitImageSrcByUnitTemplateId, unitNameByUnitTemplateId }: BattleForceToolbarProps) {
  if (units.length === 0) {
    return null;
  }

  // One spent Unit holds its whole group in place.
  const isSpent = units.some((unit) => unit.battleMovementRemaining <= 0);
  const orderedUnits = [...units].sort((a, b) => b.healthyTroops - a.healthyTroops || a.id - b.id);

  return (
    <div className="force-selection-toolbar" role="group" aria-label="Selected force">
      <div className={`force-selection-toolbar__group${units[0].commandId == null ? "" : " force-selection-toolbar__group--command"}`}>
        {orderedUnits.map((unit) => {
          const name = unitNameByUnitTemplateId?.get(unit.unitTemplateId);
          const troops = unit.healthyTroops + unit.injuredTroops;
          const movement = `${formatMovementPoints(unit.battleMovementRemaining)} / ${formatMovementPoints(unit.battleMovementPoints)}`;

          return (
            <Tooltip key={unit.id} content={name}>
              <div
                role="img"
                aria-label={`${name ?? "Unit"}: ${troops} troops, ${movement} movement points`}
                className="inline-flex flex-col items-center gap-0.5 rounded-[10px] border border-slate-400/45 bg-slate-50 px-1.5 py-[3px] text-slate-900">
                <span
                  style={{ width: MARKER_SIZE_PX, height: MARKER_SIZE_PX }}
                  className={`force-selection-toolbar__marker${isSpent ? " force-selection-toolbar__marker--spent" : ""}`}>
                  <ObservedForce force={unit} unitInstanceCount={1} unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId} hasFallbackImage />
                </span>
                <span className="force-selection-toolbar__troops">{troops}</span>
                <span className="force-selection-toolbar__status">{movement} MP</span>
              </div>
            </Tooltip>
          );
        })}
      </div>
    </div>
  );
}
