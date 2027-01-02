import type { OwnBattleMapUnit } from "@/features/game/api/playerBattleMapApi";
import { isInForceOfSeveralUnits, nameOfGroup, type OwnBattlePiece } from "./battleForces";
import BattleUnitCard from "./BattleUnitCard";
import { describeLeastMovement, isGroupSpent } from "./selectBattleMapView";
import { waitingForceKey } from "./waitingForces";

export interface BattleForcesPanelProps {
  /** Every Unit the player has on the map. */
  units: readonly OwnBattleMapUnit[];
  /** Everyone the player has in the battle, deployed or not. */
  ownPieces: readonly OwnBattlePiece[];
  selectedUnitIds: ReadonlySet<number>;
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;
  /** Asks to bring a Unit into view on the map. */
  onShowUnit: (unitId: number) => void;
}

/** The player's Forces on a battle map, with the selected one apart from the rest. */
export default function BattleForcesPanel({ units, ownPieces, selectedUnitIds, onShowUnit, ...cardProps }: BattleForcesPanelProps) {
  const sections = [
    { title: "Selected Force", units: units.filter((unit) => selectedUnitIds.has(unit.id)) },
    { title: selectedUnitIds.size > 0 ? "Other deployed Forces" : "Deployed Forces", units: units.filter((unit) => !selectedUnitIds.has(unit.id)) },
  ].filter((section) => section.units.length > 0);

  return (
    <div className="flex flex-col gap-3 p-2 text-sm text-slate-800">
      {sections.length === 0 && <div>No Forces deployed.</div>}
      {sections.map((section) => (
        <section key={section.title} aria-label={section.title}>
          <div className="font-semibold">{section.title}</div>
          <div className="mt-2 flex flex-wrap gap-2">
            {groupBattleUnits(section.units).map((group) => {
              const hasBorder = isInForceOfSeveralUnits(group[0], ownPieces);

              return (
                <div
                  key={group[0].id}
                  role="group"
                  aria-label={nameOfGroup(group, ownPieces, cardProps.unitNameByUnitTemplateId)}
                  className={`force-selection-toolbar__group max-w-full flex-col items-center${hasBorder ?" force-selection-toolbar__group--command" : ""}`}>
                  <div className="flex max-w-full flex-wrap gap-1">
                    {group.map((unit) => (
                      <BattleUnitCard
                        key={unit.id}
                        units={[unit]}
                        isSpent={isGroupSpent(group)}
                        hidesMovement={hasBorder}
                        onClick={() => onShowUnit(unit.id)}
                        {...cardProps}
                      />
                    ))}
                  </div>
                  {hasBorder &&<span className="force-selection-toolbar__status">{describeLeastMovement(group)} MP</span>}
                </div>
              );
            })}
          </div>
        </section>
      ))}
    </div>
  );
}

/** The Units that move together, strongest first, with the group of the strongest Unit first. */
function groupBattleUnits(units: readonly OwnBattleMapUnit[]): OwnBattleMapUnit[][] {
  const groups = new Map<string, OwnBattleMapUnit[]>();

  for (const unit of [...units].sort((a, b) => b.healthyTroops - a.healthyTroops || a.id - b.id)) {
    const key = `${waitingForceKey(unit)}/${unit.battleGroupNumber}`;
    groups.set(key, [...(groups.get(key) ?? []), unit]);
  }

  return [...groups.values()];
}
