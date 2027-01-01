import type { BattleMapStep } from "@/features/game/api/playerBattleMapApi";
import { buildBattleNotificationGroups } from "../battleNotifications";
import { commandOf, ownUnit, playerBattleMap, undeployedUnit } from "./battleMapFixtures";

const OPEN_STEP: BattleMapStep = { x: 1, y: 2, cost: 1, isBlocked: false, isClosedByTerrain: false, refusals: [], entryRefusals: [] };
const REFUSED_STEP: BattleMapStep = { x: 2, y: 2, cost: null, isBlocked: true, isClosedByTerrain: false, refusals: ["Occupied."], entryRefusals: [] };
const UNIT_NAMES = new Map([[4, "Settler"]]);

describe("buildBattleNotificationGroups", () => {
  it.each([
    { force: "a Command of one Unit", group: [1], name: "Settler", movement: "4.5/6", slowestUnitId: 1, health: { healthy: 1, injured: 0, initialStrength: 50 } },
    { force: "a Command of several Units", group: [2, 3], name: "Command", movement: "2/6", slowestUnitId: 3, health: { healthy: 5, injured: 0, initialStrength: 100 } },
  ])("lists only the group with a step it can take, selecting one of its Units, for $force", ({ group, name, movement, slowestUnitId, health }) => {
    const map = playerBattleMap({
      units: [ownUnit(1, commandOf(1), 1), ownUnit(2, 9, 4), { ...ownUnit(3, 9, 5), battleMovementRemaining: 2 }],
      groupSteps: [[1], [2, 3]].map((battleUnitIds) => ({
        battleUnitIds,
        steps: battleUnitIds[0] === group[0] ? [REFUSED_STEP, OPEN_STEP] : [REFUSED_STEP],
        actions: [],
      })),
    });

    const groups = buildBattleNotificationGroups(map, undefined, UNIT_NAMES);

    expect(groups.map((notificationGroup) => notificationGroup.label)).toEqual(["Forces need orders"]);
    expect(groups[0].items).toHaveLength(1);
    expect(groups[0].items[0]).toMatchObject({
      label: `${name} (${movement})`,
      iconAlt: name,
      action: { kind: "select-battle-unit", battleUnitId: slowestUnitId },
      health,
    });
  });

  it("lists each Force waiting to be deployed once, however many groups it is divided into, leading to its panel", () => {
    const map = playerBattleMap({
      undeployedUnits: [
        undeployedUnit(501, "West"),
        undeployedUnit(502, "North", { commandId: 9, forceName: "The Ninth" }),
        undeployedUnit(503, "North", { commandId: 9, forceName: "The Ninth", battleGroupNumber: 1 }),
      ],
    });

    const [group] = buildBattleNotificationGroups(map, undefined, UNIT_NAMES);

    expect(group.label).toBe("Forces to deploy");
    expect(group.items.map(({ label, iconAlt, action }) => ({ label, iconAlt, action }))).toEqual([
      { label: "Settler (501)", iconAlt: "Settler", action: { kind: "show-deployment", area: "West" } },
      { label: "The Ninth (1005)", iconAlt: "The Ninth", action: { kind: "show-deployment", area: "North" } },
    ]);
  });
});
