// Which tile each part of a Force goes to when it is split on the battle map, and nothing else: no React, no API, no rendering.

import type { MoveDirection } from "@/features/game/api/forceMovementApi";
import type { BattleMapPosition, BattleMapStep, PlayerBattleMapTile } from "@/features/game/api/playerBattleMapApi";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";

import type { ResultingForce } from "./splitFormationsModel";

export type SplitLocation = "Current" | MoveDirection;

/** Row by row, so that a place in the list is also a place on the map. */
export const SPLIT_LOCATIONS: readonly SplitLocation[] = ["NorthWest", "North", "NorthEast", "West", "Current", "East", "SouthWest", "South", "SouthEast"];

export const LOCATIONS_PER_ROW = 3;

/** The most Forces a split on the battle map can make, since each needs a tile of its own. */
export const MAXIMUM_SPLIT_FORCES = SPLIT_LOCATIONS.length;

/** Where a Force being split on the battle map stands, and the ground around it. */
export interface SplitGround {
  origin: BattleMapPosition;
  steps: readonly BattleMapStep[];
  tiles: readonly PlayerBattleMapTile[];
  biomes: readonly BattleMapBiome[];
}

/** The tile each Force has been given, by the Force's id. */
export type Placements = ReadonlyMap<number, SplitLocation>;

/** "North-West", "Current" and so on. */
export function splitLocationName(location: SplitLocation): string {
  return location.replace(/(?<=[a-z])(?=[A-Z])/, "-");
}

export function splitLocationPosition(location: SplitLocation, origin: BattleMapPosition): BattleMapPosition {
  const index = SPLIT_LOCATIONS.indexOf(location);

  return { x: origin.x + (index % LOCATIONS_PER_ROW) - 1, y: origin.y + Math.floor(index / LOCATIONS_PER_ROW) - 1 };
}

/** Why any of these units cannot go there, each reason once. Always empty for the tile they stand on. */
export function locationRefusals(location: SplitLocation, battleUnitIds: readonly number[], ground: SplitGround): string[] {
  if (location === "Current") {
    return [];
  }

  const { x, y } = splitLocationPosition(location, ground.origin);
  const step = ground.steps.find((candidate) => candidate.x === x && candidate.y === y);

  if (step == null) {
    return ["This tile has not been explored."];
  }

  return [...new Set(step.entryRefusals.filter(({ battleUnitId }) => battleUnitIds.includes(battleUnitId)).map(({ reason }) => reason))];
}

/** Whether none of these units can go there. */
export function isClosedToAll(location: SplitLocation, battleUnitIds: readonly number[], ground: SplitGround): boolean {
  return battleUnitIds.every((id) => locationRefusals(location, [id], ground).length > 0);
}

/** Puts a Force on a tile. Any Force already there loses its place. */
export function placeForce(placements: Placements, forceId: number, location: SplitLocation): Placements {
  return new Map([...placements].filter(([id, taken]) => id !== forceId && taken !== location)).set(forceId, location);
}

/** The first Force on the current tile, and the others where they were placed, unless they are gone or can no longer enter their tile. */
export function resolvePlacements(placements: Placements, forces: readonly ResultingForce[], ground: SplitGround): Placements {
  const [stayingForce, ...movingForces] = forces;
  const resolved = new Map<number, SplitLocation>([[stayingForce.id, "Current"]]);

  for (const force of movingForces) {
    const location = placements.get(force.id);

    if (location != null && location !== "Current" && locationRefusals(location, unitIdsOf(force), ground).length === 0) {
      resolved.set(force.id, location);
    }
  }

  return resolved;
}

/** The units in a Force. On the battle map these are their ids in the battle. */
export function unitIdsOf(force: ResultingForce): number[] {
  return force.pieces.map((piece) => piece.unitInstanceId);
}
