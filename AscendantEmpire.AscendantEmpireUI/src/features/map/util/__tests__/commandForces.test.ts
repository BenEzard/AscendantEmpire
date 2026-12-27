import type { ObservedForceTile } from "../../components/TileTypes";
import { groupUnitsIntoForces } from "../commandForces";

function unit(overrides: Partial<ObservedForceTile>): ObservedForceTile {
  return {
    id: 1,
    recordType: 1,
    commandId: null,
    ownerPlayerId: 1,
    unitTemplateId: 1,
    healthyTroops: 50,
    injuredTroops: 0,
    initialStrength: 50,
    hasCampaignMovementRemaining: true,
    campaignMovementRemaining: 2,
    campaignMovementPoints: 2,
    battleMovementRemaining: null,
    building: null,
    ...overrides,
  };
}

describe("groupUnitsIntoForces", () => {
  it("sums a Command up under its strongest unit, and leaves lone units as they are", () => {
    const lone = unit({ id: 9 });

    const forces = groupUnitsIntoForces([
      unit({ id: 1, commandId: 40, unitTemplateId: 5, healthyTroops: 10, injuredTroops: 5, initialStrength: 20 }),
      lone,
      unit({
        id: 2,
        commandId: 40,
        unitTemplateId: 6,
        healthyTroops: 70,
        initialStrength: 80,
        hasCampaignMovementRemaining: false,
        campaignMovementRemaining: -1,
        campaignMovementPoints: 3,
      }),
    ]);

    expect(forces).toHaveLength(2);
    expect(forces[0]).toMatchObject({
      id: 2,
      commandId: 40,
      unitTemplateId: 6,
      healthyTroops: 80,
      injuredTroops: 5,
      initialStrength: 100,
      hasCampaignMovementRemaining: false,
      campaignMovementRemaining: -1,
      campaignMovementPoints: 3,
    });
    expect(forces[1]).toBe(lone);
  });

  it("keeps an enemy Command's movement masked", () => {
    const masked = { ownerPlayerId: 2, commandId: 40, campaignMovementRemaining: null, campaignMovementPoints: null };

    const [command] = groupUnitsIntoForces([unit({ id: 1, ...masked }), unit({ id: 2, ...masked })]);

    expect(command.campaignMovementRemaining).toBeNull();
    expect(command.campaignMovementPoints).toBeNull();
  });
});
