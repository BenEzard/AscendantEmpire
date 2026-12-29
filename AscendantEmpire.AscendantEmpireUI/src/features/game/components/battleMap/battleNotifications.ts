import unitIconSrc from "@/assets/units/centurion_40px.png";
import type { PlayerBattleMap } from "@/features/game/api/playerBattleMapApi";
import { formatMovementPoints } from "@/features/game/util/formatMovementPoints";
import { notificationGroupTypeMeta, type NotificationForceHealth, type NotificationGroup, type NotificationGroupType, type NotificationItem } from "@/features/notifications/types";
import { groupWaitingForces, waitingForceKey } from "./waitingForces";

interface TroopCounts {
  unitTemplateId: number;
  healthyTroops: number;
  injuredTroops: number;
  initialStrength: number;
}

/** What the player still has to do on a battle map during their own battle turn: Forces to deploy, then groups with a step they can take. */
export function buildBattleNotificationGroups(
  map: PlayerBattleMap,
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>,
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>,
): NotificationGroup[] {
  const unitNameOf = (unitTemplateId: number) => unitNameByUnitTemplateId?.get(unitTemplateId) ?? "Unit";

  const describeTroops = (units: readonly TroopCounts[]) => {
    const strongest = units.reduce((best, unit) => (unit.healthyTroops > best.healthyTroops ? unit : best));

    return {
      iconSrc: unitImageSrcByUnitTemplateId?.get(strongest.unitTemplateId) ?? unitIconSrc,
      iconAlt: units.length > 1 ? "Command" : "Unit",
      isHandled: false,
      health: totalHealth(units),
    };
  };

  const toDeploy = groupWaitingForces(map.undeployedUnits).map<NotificationItem>(({ key, units }) => {
    const waiting = map.undeployedUnits.find((unit) => waitingForceKey(unit) === key)!;
    const name = waiting.commandId == null ? unitNameOf(waiting.unitTemplateId) : (waiting.commandName ?? "Command");
    const troops = describeTroops(units);

    return {
      ...troops,
      id: `battle-deploy:${key}`,
      label: `${name} (${troops.health.healthy})`,
      action: { kind: "show-deployment", area: waiting.deploymentArea },
    };
  });

  const needOrders = map.groupSteps.flatMap<NotificationItem>(({ battleUnitIds, steps }) => {
    const units = map.units.filter((unit) => battleUnitIds.includes(unit.id));

    if (units.length === 0 || !steps.some((step) => step.refusals.length === 0)) {
      return [];
    }

    // The Unit with the least movement left decides how far its group goes.
    const slowest = units.reduce((least, unit) => (unit.battleMovementRemaining < least.battleMovementRemaining ? unit : least));
    const name = units.length > 1 ? "Command" : unitNameOf(slowest.unitTemplateId);

    return [
      {
        ...describeTroops(units),
        id: `battle-orders:${battleUnitIds[0]}`,
        label: `${name} (${formatMovementPoints(slowest.battleMovementRemaining)}/${formatMovementPoints(slowest.battleMovementPoints)})`,
        action: { kind: "select-battle-unit", battleUnitId: slowest.id },
      },
    ];
  });

  return [toGroup("force-to-deploy", toDeploy), toGroup("unit-needs-orders", needOrders)].filter((group) => group.items.length > 0);
}

function toGroup(type: NotificationGroupType, items: NotificationItem[]): NotificationGroup {
  return { type, label: notificationGroupTypeMeta[type].label, items };
}

function totalHealth(units: readonly TroopCounts[]): NotificationForceHealth {
  return units.reduce(
    (sum, unit) => ({
      healthy: sum.healthy + unit.healthyTroops,
      injured: sum.injured + unit.injuredTroops,
      initialStrength: sum.initialStrength + unit.initialStrength,
    }),
    { healthy: 0, injured: 0, initialStrength: 0 },
  );
}
