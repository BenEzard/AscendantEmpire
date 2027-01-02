import Tooltip from "@/components/ui/Tooltip";
import type { OwnBattleMapUnit } from "@/features/game/api/playerBattleMapApi";
import ObservedForce from "@/features/map/components/ObservedForce";
import { describeLeastMovement } from "./selectBattleMapView";

const MARKER_SIZE_PX = 50;

export interface BattleUnitCardProps {
  /** One Unit, or several of the same template to show as one. Never empty. */
  units: readonly OwnBattleMapUnit[];
  /** Whether the group it moves with is held in place, which fades the picture. */
  isSpent: boolean;
  /** Leaves the movement out, for a group that shows its own. */
  hidesMovement?: boolean;
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;
  onClick: () => void;
}

/** A button with a picture with the healthy and injured troops of its Units added together, and the movement of the one with least left. */
export default function BattleUnitCard({
  units,
  isSpent,
  hidesMovement = false,
  unitImageSrcByUnitTemplateId,
  unitNameByUnitTemplateId,
  onClick,
}: BattleUnitCardProps) {
  const force = {
    unitTemplateId: units[0].unitTemplateId,
    healthyTroops: total(units, (unit) => unit.healthyTroops),
    injuredTroops: total(units, (unit) => unit.injuredTroops),
    initialStrength: total(units, (unit) => unit.initialStrength),
  };

  const name = unitNameByUnitTemplateId?.get(force.unitTemplateId);
  const movement = hidesMovement ? null : describeLeastMovement(units);
  const label = `${name ?? "Unit"}: ${force.healthyTroops} healthy, ${force.injuredTroops} injured${movement == null ? "" : `, ${movement} movement points`}`;

  return (
    <Tooltip content={name}>
      <button
        type="button"
        aria-label={label}
        className="inline-flex cursor-pointer flex-col items-center gap-0.5 rounded-[10px] border border-slate-400/45 bg-slate-50 px-1.5 py-[3px] text-slate-900 hover:bg-sky-100"
        onClick={onClick}>
        <span
          style={{ width: MARKER_SIZE_PX, height: MARKER_SIZE_PX }}
          className={`force-selection-toolbar__marker${isSpent ? " force-selection-toolbar__marker--spent" : ""}`}>
          <ObservedForce force={force} unitInstanceCount={1} unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId} hasFallbackImage />
        </span>
        <span className="force-selection-toolbar__troops">
          {force.healthyTroops}/{force.injuredTroops}
        </span>
        {movement != null && <span className="force-selection-toolbar__status">{movement} MP</span>}
      </button>
    </Tooltip>
  );
}

function total(units: readonly OwnBattleMapUnit[], amountOf: (unit: OwnBattleMapUnit) => number): number {
  return units.reduce((sum, unit) => sum + amountOf(unit), 0);
}
