import type { BattleMapStep } from "@/features/game/api/playerBattleMapApi";
import { buildBattleNotificationGroups } from "../battleNotifications";
import { ownUnit, playerBattleMap, undeployedUnit } from "./battleMapFixtures";

const OPEN_STEP: BattleMapStep = { x: 1, y: 2, cost: 1, isBlocked: false, isClosedByTerrain: false, refusals: [], entryRefusals: [] };
const REFUSED_STEP: BattleMapStep = { x: 2, y: 2, cost: null, isBlocked: true, isClosedByTerrain: false, refusals: ["Occupied."], entryRefusals: [] };
const UNIT_NAMES = new Map([[4, "Settler"]]);

describe("buildBattleNotificationGroups", () => {
  it("lists only the groups with a step they can take, each selecting one of its Units", () => {
    const map = playerBattleMap({
      units: [ownUnit(1, null, 1), ownUnit(2, 9, 4), { ...ownUnit(3, 9, 5), battleMovementRemaining: 2 }],
      groupSteps: [
        { battleUnitIds: [1], steps: [REFUSED_STEP], actions: [] },
        { battleUnitIds: [2, 3], steps: [REFUSED_STEP, OPEN_STEP], actions: [] },
      ],
    });

    const groups = buildBattleNotificationGroups(map, undefined, UNIT_NAMES);

    expect(groups.map((group) => group.label)).toEqual(["Forces need orders"]);
    expect(groups[0].items).toHaveLength(1);
    expect(groups[0].items[0]).toMatchObject({
      label: "Command (2/6)",
      action: { kind: "select-battle-unit", battleUnitId: 3 },
      health: { healthy: 5, injured: 0, initialStrength: 100 },
    });
  });

  it("lists each Force waiting to be deployed once, however many groups it is divided into, leading to its panel", () => {
    const map = playerBattleMap({
      undeployedUnits: [
        undeployedUnit(501, "West"),
        undeployedUnit(502, "North", { commandId: 9, commandName: "The Ninth" }),
        undeployedUnit(503, "North", { commandId: 9, commandName: "The Ninth", battleGroupNumber: 1 }),
      ],
    });

    const [group] = buildBattleNotificationGroups(map, undefined, UNIT_NAMES);

    expect(group.label).toBe("Forces to deploy");
    expect(group.items.map(({ label, action }) => ({ label, action }))).toEqual([
      { label: "Settler (501)", action: { kind: "show-deployment", area: "West" } },
      { label: "The Ninth (1005)", action: { kind: "show-deployment", area: "North" } },
    ]);
  });
});
