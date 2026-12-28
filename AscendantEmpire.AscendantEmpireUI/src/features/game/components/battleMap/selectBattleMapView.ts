import type { BattleMapUnit, PlayerBattleMap } from "@/features/game/api/playerBattleMapApi";

export interface BattleMapSelectionView {
  selectedUnitIds: ReadonlySet<number>;
  /** Tiles the selection can see, as `"x,y"`. */
  watchedTileKeys: ReadonlySet<string>;
  enemies: readonly BattleMapUnit[];
}

const NOTHING_SELECTED: BattleMapSelectionView = { selectedUnitIds: new Set(), watchedTileKeys: new Set(), enemies: [] };

/** What the selected Unit sees, or its whole group when it belongs to a Command. Forces do not share what they see on a battle map. */
export function selectBattleMapView(map: PlayerBattleMap, selectedUnitId: number | null): BattleMapSelectionView {
  const selected = map.units.find((unit) => unit.id === selectedUnitId);

  if (selected == null) {
    return NOTHING_SELECTED;
  }

  const { commandId, battleGroupNumber } = selected;
  const selectedUnits =
    commandId == null ? [selected] : map.units.filter((unit) => unit.commandId === commandId && unit.battleGroupNumber === battleGroupNumber);
  const recordType = commandId == null ? "Unit" : "Command";
  const observer = map.observers.find(
    (candidate) =>
      candidate.recordType === recordType && candidate.id === (commandId ?? selected.id) && candidate.battleGroupNumber === battleGroupNumber,
  );

  return {
    selectedUnitIds: new Set(selectedUnits.map((unit) => unit.id)),
    watchedTileKeys: new Set(observer?.watchedTiles.map((tile) => `${tile.x},${tile.y}`)),
    enemies: observer?.enemies ?? [],
  };
}
