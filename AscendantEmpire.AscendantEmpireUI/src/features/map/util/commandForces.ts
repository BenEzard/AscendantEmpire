import type { ObservedForceTile } from "../components/TileTypes";

/** Whether two units belong to the same Force: the same Command, or the very same lone unit. */
export function isSameForce(a: ObservedForceTile, b: ObservedForceTile): boolean {
  return a.commandId == null ? a.id === b.id : a.commandId === b.commandId;
}

/** Shows a Command's units as one entry, under the id and picture of its strongest unit and with the movement of the unit that has least left. */
function summariseCommand(units: ObservedForceTile[]): ObservedForceTile {
  const strongest = units.reduce((best, unit) => (unit.healthyTroops > best.healthyTroops ? unit : best));
  const slowest = units.reduce((least, unit) =>
    (unit.campaignMovementRemaining ?? Infinity) < (least.campaignMovementRemaining ?? Infinity) ? unit : least,
  );
  const total = (amountOf: (unit: ObservedForceTile) => number) => units.reduce((sum, unit) => sum + amountOf(unit), 0);

  return {
    ...strongest,
    healthyTroops: total((unit) => unit.healthyTroops),
    injuredTroops: total((unit) => unit.injuredTroops),
    initialStrength: total((unit) => unit.initialStrength),
    hasCampaignMovementRemaining: units.every((unit) => unit.hasCampaignMovementRemaining),
    campaignMovementRemaining: slowest.campaignMovementRemaining,
    campaignMovementPoints: slowest.campaignMovementPoints,
    building: units.find((unit) => unit.building != null)?.building ?? null,
  };
}

/**
 * Turns the units on a tile into the Forces the player sees: one entry per Command, and one per lone unit.
 *
 * An entry's id is still a unit's id, so it can be looked up among the units it came from.
 */
export function groupUnitsIntoForces(units: readonly ObservedForceTile[]): ObservedForceTile[] {
  return units
    .filter((unit, index) => units.findIndex((other) => isSameForce(unit, other)) === index)
    .map((first) => {
      const members = units.filter((unit) => isSameForce(first, unit));

      return members.length === 1 ? first : summariseCommand(members);
    });
}

/** Names a Force for the player by the id that identifies it. */
export function describeForceId(force: ObservedForceTile): string {
  return force.commandId == null ? `Force #${force.id}` : `Command #${force.commandId}`;
}
