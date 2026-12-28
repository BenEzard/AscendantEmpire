import type { BattleMapUnit, PlayerBattleMap } from "@/features/game/api/playerBattleMapApi";

export interface BattleMapSelectionView {
  selectedUnitIds: ReadonlySet<number>;
  /** Tiles the selection can see, as `"x,y"`. */
  watchedTileKeys: ReadonlySet<string>;
  enemies: readonly BattleMapUnit[];
}

const NOTHING_SELECTED: BattleMapSelectionView = { selectedUnitIds: new Set(), watchedTileKeys: new Set(), enemies: [] };

/** Selects a Unit with its battle group, and shows what its whole Force sees. Separate Forces do not share what they see on a battle map. */
export function selectBattleMapView(map: PlayerBattleMap, selectedUnitId: number | null): BattleMapSelectionView {
  const selected = map.units.find((unit) => unit.id === selectedUnitId);

  if (selected == null) {
    return NOTHING_SELECTED;
  }

  const { commandId, unitInstanceId, battleGroupNumber } = selected;
  const selectedUnits = map.units.filter(
    (unit) =>
      unit.battleGroupNumber === battleGroupNumber && (commandId == null ? unit.unitInstanceId === unitInstanceId : unit.commandId === commandId),
  );
  const recordType = commandId == null ? "Unit" : "Command";
  const observer = map.observers.find((candidate) => candidate.recordType === recordType && candidate.id === (commandId ?? unitInstanceId));

  return {
    selectedUnitIds: new Set(selectedUnits.map((unit) => unit.id)),
    watchedTileKeys: new Set(observer?.watchedTiles.map((tile) => `${tile.x},${tile.y}`)),
    enemies: observer?.enemies ?? [],
  };
}
