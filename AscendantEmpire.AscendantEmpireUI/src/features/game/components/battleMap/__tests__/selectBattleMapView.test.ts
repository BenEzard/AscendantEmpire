import { selectBattleMapView } from "../selectBattleMapView";
import { commandOf, ENEMY_OF_COMMAND, ENEMY_OF_COMMAND_OF_ONE, observer, ownUnit, playerBattleMap } from "./battleMapFixtures";

const NOTHING = { selectedUnitIds: new Set(), watchedTileKeys: new Set(), enemies: [] };

describe("selectBattleMapView", () => {
  it("shows nothing when nothing is selected", () => {
    expect(selectBattleMapView(playerBattleMap(), null)).toEqual(NOTHING);
  });

  it("shows a Command of one Unit only what it watches", () => {
    expect(selectBattleMapView(playerBattleMap(), 1)).toEqual({
      selectedUnitIds: new Set([1]),
      watchedTileKeys: new Set(["1,3"]),
      enemies: [ENEMY_OF_COMMAND_OF_ONE],
    });
  });

  it("selects the whole Command through any of its Units", () => {
    expect(selectBattleMapView(playerBattleMap(), 2)).toEqual({
      selectedUnitIds: new Set([2, 3]),
      watchedTileKeys: new Set(["4,3"]),
      enemies: [ENEMY_OF_COMMAND],
    });
  });

  it("selects only the Unit's own group of a divided Command", () => {
    const map = playerBattleMap({
      units: [ownUnit(2, 9, 4), { ...ownUnit(3, 9, 5), battleGroupNumber: 1 }],
      observers: [observer(9, 4, [ENEMY_OF_COMMAND])],
    });

    expect(selectBattleMapView(map, 2)).toMatchObject({ selectedUnitIds: new Set([2]), enemies: [ENEMY_OF_COMMAND] });
    expect(selectBattleMapView(map, 3)).toMatchObject({ selectedUnitIds: new Set([3]), enemies: [ENEMY_OF_COMMAND] });
  });

  it("selects one piece of a divided Unit, and shows what all of them see", () => {
    const map = playerBattleMap({
      units: [
        { ...ownUnit(501, commandOf(1), 1), unitInstanceId: 1 },
        { ...ownUnit(502, commandOf(1), 4), unitInstanceId: 1, battleGroupNumber: 1 },
      ],
      observers: [observer(commandOf(1), 1, [ENEMY_OF_COMMAND_OF_ONE])],
    });

    expect(selectBattleMapView(map, 501)).toMatchObject({ selectedUnitIds: new Set([501]), enemies: [ENEMY_OF_COMMAND_OF_ONE] });
    expect(selectBattleMapView(map, 502)).toMatchObject({ selectedUnitIds: new Set([502]), enemies: [ENEMY_OF_COMMAND_OF_ONE] });
  });

  it("never mixes up a Unit and a Command with the same id", () => {
    const map = playerBattleMap({
      units: [ownUnit(9, commandOf(9), 1), ownUnit(2, 9, 4)],
      observers: [observer(9, 4, [ENEMY_OF_COMMAND]), observer(commandOf(9), 1, [ENEMY_OF_COMMAND_OF_ONE])],
    });

    expect(selectBattleMapView(map, 9)).toMatchObject({ selectedUnitIds: new Set([9]), enemies: [ENEMY_OF_COMMAND_OF_ONE] });
    expect(selectBattleMapView(map, 2)).toMatchObject({ selectedUnitIds: new Set([2]), enemies: [ENEMY_OF_COMMAND] });
  });

  it("clears a selection that is no longer on the map", () => {
    expect(selectBattleMapView(playerBattleMap(), 99)).toEqual(NOTHING);
  });
});
