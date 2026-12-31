import type { OwnBattleMapUnit } from "@/features/game/api/playerBattleMapApi";
import BattleUnitCard from "./BattleUnitCard";
import { describeLeastMovement, isGroupSpent } from "./selectBattleMapView";

export interface BattleForceToolbarProps {
  /** Every Unit of the selected group. */
  units: readonly OwnBattleMapUnit[];
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;
  /** Asks to bring a Unit into view on the map. */
  onShowUnit: (unitId: number) => void;
}

/** The selected Force on a battle map: one card for each unit template in it, strongest first. A Command's movement is shown once, below its cards. */
export default function BattleForceToolbar({ units, onShowUnit, ...cardProps }: BattleForceToolbarProps) {
  if (units.length === 0) {
    return null;
  }

  const isCommand = units[0].commandId != null;
  const healthyTroopsOf = (unitsOfType: readonly OwnBattleMapUnit[]) => unitsOfType.reduce((sum, unit) => sum + unit.healthyTroops, 0);
  const unitsByType = [...new Set(units.map((unit) => unit.unitTemplateId))]
    .map((unitTemplateId) => units.filter((unit) => unit.unitTemplateId === unitTemplateId))
    .sort((a, b) => healthyTroopsOf(b) - healthyTroopsOf(a) || a[0].unitTemplateId - b[0].unitTemplateId);

  return (
    <div className="force-selection-toolbar" role="group" aria-label="Selected force">
      <div className={isCommand ? "force-selection-toolbar__group force-selection-toolbar__group--command flex-col items-center" : "force-selection-toolbar__group"}>
        <div className="flex gap-1">
          {unitsByType.map((unitsOfType) => (
            <BattleUnitCard
              key={unitsOfType[0].unitTemplateId}
              units={unitsOfType}
              isSpent={isGroupSpent(units)}
              hidesMovement={isCommand}
              onClick={() => onShowUnit(unitsOfType[0].id)}
              {...cardProps}
            />
          ))}
        </div>
        {isCommand && <span className="force-selection-toolbar__status">{describeLeastMovement(units)} MP</span>}
      </div>
    </div>
  );
}
