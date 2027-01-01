import { groupWaitingForces } from "../waitingForces";
import { commandOf, undeployedUnit } from "./battleMapFixtures";

describe("groupWaitingForces", () => {
  it("adds the waiting pieces of a Unit together", () => {
    const forces = groupWaitingForces([
      undeployedUnit(501, "West", { unitInstanceId: 1, initialStrength: 30, healthyTroops: 20, injuredTroops: 4 }),
      undeployedUnit(502, "West", { unitInstanceId: 1, initialStrength: 20, healthyTroops: 15, injuredTroops: 1, battleGroupNumber: 1 }),
    ]);

    expect(forces).toEqual([
      {
        key: `command-${commandOf(1)}`,
        forceName: "Settler",
        units: [{ id: 1, unitTemplateId: 4, initialStrength: 50, healthyTroops: 35, injuredTroops: 5 }],
        pieces: [
          { unitInstanceId: 1, size: 30, battleGroupNumber: null },
          { unitInstanceId: 1, size: 20, battleGroupNumber: 1 },
        ],
      },
    ]);
  });

  it("keeps a Command's Units together, apart from a Command of one whose Unit has the same id as it", () => {
    const forces = groupWaitingForces([undeployedUnit(9, "West"), undeployedUnit(2, "West", { commandId: 9 }), undeployedUnit(3, "West", { commandId: 9 })]);

    expect(forces.map(({ key, units }) => [key, units.map((unit) => unit.id)])).toEqual([
      [`command-${commandOf(9)}`, [9]],
      ["command-9", [2, 3]],
    ]);
  });
});
