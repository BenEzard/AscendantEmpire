import type { UndeployedUnit } from "@/features/game/api/playerBattleMapApi";
import type { FieldedUnit } from "@/features/game/components/splitForce/SplitFormationsDialog";
import type { BattlePiece } from "@/features/game/components/splitForce/splitFormationsModel";

/** A Command or a lone Unit with troops still to deploy. */
export interface WaitingForce {
  /** `command-9` or `unit-1`. */
  key: string;
  forceName: string;
  /** One entry for each Unit, with its waiting pieces added together. `id` is the Unit's own, not the piece's. */
  units: FieldedUnit[];
  pieces: BattlePiece[];
}

export function waitingForceKey({ commandId, unitInstanceId }: Pick<UndeployedUnit, "commandId" | "unitInstanceId">): string {
  return commandId == null ? `unit-${unitInstanceId}` : `command-${commandId}`;
}

/** Everything waiting to be deployed, by the Force it belongs to. */
export function groupWaitingForces(undeployed: readonly UndeployedUnit[]): WaitingForce[] {
  return [...new Set(undeployed.map(waitingForceKey))].map((key) => {
    const waiting = undeployed.filter((piece) => waitingForceKey(piece) === key);
    const unitsById = new Map<number, FieldedUnit>();

    for (const { unitInstanceId, unitTemplateId, healthyTroops, injuredTroops, initialStrength } of waiting) {
      const unit = unitsById.get(unitInstanceId);

      unitsById.set(unitInstanceId, {
        id: unitInstanceId,
        unitTemplateId,
        healthyTroops: healthyTroops + (unit?.healthyTroops ?? 0),
        injuredTroops: injuredTroops + (unit?.injuredTroops ?? 0),
        initialStrength: initialStrength + (unit?.initialStrength ?? 0),
      });
    }

    return {
      key,
      forceName: waiting[0].forceName,
      units:[...unitsById.values()],
      pieces: waiting.map(({ unitInstanceId, initialStrength, battleGroupNumber }) => ({ unitInstanceId, size: initialStrength, battleGroupNumber })),
    };
  });
}
