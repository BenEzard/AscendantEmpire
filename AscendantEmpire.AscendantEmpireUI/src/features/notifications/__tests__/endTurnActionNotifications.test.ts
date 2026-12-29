import type { PossibleAction } from "@/features/game/api/turnApi";
import unitIconSrc from "@/assets/units/centurion_40px.png";
import { buildEndTurnActionGroups } from "../endTurnActionNotifications";

function forceAction(overrides: Partial<PossibleAction> = {}): PossibleAction {
  return {
    category: "Military",
    type: "ForceNeedsOrders",
    description: "Settler (0.5/1)",
    isHighPriority: false,
    xCoord: 3,
    yCoord: 4,
    id: 11,
    recordTypeId: 1,
    unitTemplateId: 5,
    healthyCount: 60,
    injuredCount: 15,
    initialStrength: 100,
    ...overrides,
  };
}

describe("buildEndTurnActionGroups", () => {
  it("groups a Force with movement left under the Forces heading, labelled as the server worded it", () => {
    const [group] = buildEndTurnActionGroups([forceAction()]);

    expect(group.label).toBe("Forces need orders");
    expect(group.items[0].label).toBe("Settler (0.5/1)");
  });

  it("draws the Force with its own template's image when the lookup has it", () => {
    const [group] = buildEndTurnActionGroups([forceAction()], new Map([[5, "/units/settler.png"]]));

    expect(group.items[0].iconSrc).toBe("/units/settler.png");
    expect(group.items[0].iconAlt).toBe("Unit");
  });

  it("falls back to the generic soldier while the template's image is unknown", () => {
    const [group] = buildEndTurnActionGroups([forceAction()], new Map());

    expect(group.items[0].iconSrc).toBe(unitIconSrc);
  });

  it("selects the Force on click, keeping its tile to pan to", () => {
    const [group] = buildEndTurnActionGroups([forceAction()]);

    expect(group.items[0].action).toEqual({ kind: "select-force", forceId: 11, recordTypeId: 1 });
    expect(group.items[0].location).toEqual({ x: 3, y: 4 });
  });

  it("carries the Force's health for its health bar", () => {
    const [group] = buildEndTurnActionGroups([forceAction()]);

    expect(group.items[0].health).toEqual({ healthy: 60, injured: 15, initialStrength: 100 });
  });

  it("leaves health off an action that is not about a Force", () => {
    const [group] = buildEndTurnActionGroups([
      forceAction({ category: "Technology", type: "ResearchSelection", recordTypeId: 0, healthyCount: null, injuredCount: null, initialStrength: null }),
    ]);

    expect(group.items[0].health).toBeUndefined();
  });

  it("carries the server's high-priority flag onto the item", () => {
    const [group] = buildEndTurnActionGroups([forceAction({ category: "Technology", type: "ResearchSelection", isHighPriority: true })]);

    expect(group.items[0].isHighPriority).toBe(true);
  });

  it("lists a Force in peril under its own heading as well as under orders, each selecting the Force and panning to it", () => {
    const groups = buildEndTurnActionGroups([
      forceAction(),
      forceAction({ type: "ForceInPeril", description: "Starvation imminent.", isHighPriority: true }),
    ]);

    const peril = groups.find((group) => group.type === "force-in-peril");
    const orders = groups.find((group) => group.type === "unit-needs-orders");

    expect(peril?.label).toBe("Forces in peril");
    expect(peril?.items[0].isHighPriority).toBe(true);
    expect(peril?.items[0].action).toEqual({ kind: "select-force", forceId: 11, recordTypeId: 1 });
    expect(peril?.items[0].location).toEqual({ x: 3, y: 4 });
    expect(orders?.items[0].isHighPriority).toBe(false);
    expect(peril?.items[0].id).not.toBe(orders?.items[0].id);
  });

  it("lists a Force that has orders under its own heading, with the reason beneath its name, and selects it on click", () => {
    const [group] = buildEndTurnActionGroups([forceAction({ type: "ForceHasOrders", description: "Settler", detail: "Building Settlement" })]);

    expect(group.label).toBe("Forces have orders");
    expect(group.items[0].label).toBe("Settler");
    expect(group.items[0].detail).toBe("Building Settlement");
    expect(group.items[0].action).toEqual({ kind: "select-force", forceId: 11, recordTypeId: 1 });
    expect(group.items[0].location).toEqual({ x: 3, y: 4 });
  });

  it("opens a battle's own map on click, without panning the campaign map to it", () => {
    const [group] = buildEndTurnActionGroups([
      forceAction({ type: "BattleNeedsOrders", description: "Battle at (3, 4): 2 units can still move", id: 42, recordTypeId: 0, unitTemplateId: null }),
    ]);

    expect(group.label).toBe("Battles");
    expect(group.items[0].action).toEqual({ kind: "open-battle-map", x: 3, y: 4 });
    expect(group.items[0].location).toBeUndefined();
  });
});
