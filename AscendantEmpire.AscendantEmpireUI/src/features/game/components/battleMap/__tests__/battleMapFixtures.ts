import type {
  BattleDeploymentArea,
  BattleMapObserver,
  BattleMapUnit,
  OwnBattleMapUnit,
  PlayerBattleMap,
  UndeployedUnit,
} from "@/features/game/api/playerBattleMapApi";

export const SIZE = 8;

export const ENEMY_OF_COMMAND_OF_ONE: BattleMapUnit = {
  id: 101,
  x: 2,
  y: 2,
  ownerPlayerId: 20,
  unitTemplateId: 5,
  healthyTroops: 30,
  injuredTroops: 10,
  initialStrength: 50,
};

export const ENEMY_OF_COMMAND: BattleMapUnit = { ...ENEMY_OF_COMMAND_OF_ONE, id: 102, x: 6, y: 6, ownerPlayerId: 30 };

/** The Command of a Unit by itself. Never the Unit's own id, so that a test fails if the two are mixed up. */
export const commandOf = (unitInstanceId: number) => 1000 + unitInstanceId;

export const ownUnit = (id: number, commandId: number, x: number): OwnBattleMapUnit => ({
  id,
  x,
  y: 3,
  ownerPlayerId: 10,
  unitTemplateId: 4,
  healthyTroops: id,
  injuredTroops: 0,
  initialStrength: 50,
  unitInstanceId: id,
  commandId,
  forceName: commandId === commandOf(id) ? "Settler" : "Command",
  battleGroupNumber: null,
  battleMovementRemaining: 4.5,
  battleMovementPoints: 6,
});

export const undeployedUnit = (id: number, deploymentArea: BattleDeploymentArea, overrides: Partial<UndeployedUnit> = {}): UndeployedUnit => ({
  id,
  unitInstanceId: id,
  deploymentArea,
  commandId: commandOf(overrides.unitInstanceId ?? id),
  forceName: overrides.commandId == null ? "Settler" : "Command",
  battleGroupNumber: null,
  unitTemplateId: 4,
  healthyTroops: id,
  injuredTroops: 0,
  initialStrength: 50,
  ...overrides,
});

export const observer = (commandId: number, x: number, enemies: BattleMapUnit[]): BattleMapObserver => ({
  recordType: "Command",
  id: commandId,
  watchedTiles: [{ x, y: 3 }],
  enemies,
});

/** Unit 1 in a Command of one, and Units 2 and 3 in Command 9. Everything is explored but the south-east corner. */
export const playerBattleMap = (overrides: Partial<PlayerBattleMap> = {}): PlayerBattleMap => ({
  battleId: null,
  size: SIZE,
  tiles: Array.from({ length: SIZE * SIZE }, (_, index) => {
    const isExplored = index !== SIZE * SIZE - 1;

    return {
      x: index % SIZE,
      y: Math.floor(index / SIZE),
      biomeTypeId: isExplored ? ("Grassland" as const) : null,
      battleMapBiomeTypeId: isExplored ? ("Grassland" as const) : null,
      altitudeLevel: isExplored ? 0 : null,
      hasTree: isExplored ? false : null,
    };
  }),
  observers: [observer(commandOf(1), 1, [ENEMY_OF_COMMAND_OF_ONE]), observer(9, 4, [ENEMY_OF_COMMAND])],
  units: [ownUnit(1, commandOf(1), 1), ownUnit(2, 9, 4), ownUnit(3, 9, 5)],
  groupSteps: [],
  undeployedUnits: [],
  ...overrides,
});
