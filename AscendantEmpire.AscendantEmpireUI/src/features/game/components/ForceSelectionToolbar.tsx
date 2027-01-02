import { useEffect, useRef } from "react";
import Tooltip from "@/components/ui/Tooltip";
import ObservedForce from "@/features/map/components/ObservedForce";
import { TILE_SIZE_PX } from "@/features/map/components/TileGrid";
import type { ObservedForceTile } from "@/features/map/components/TileTypes";
import { groupUnitsIntoForces, isSameForce } from "@/features/map/util/commandForces";
import type { ForceBuildingProgress } from "@/types/map/ForceBuildingProgress";
import { formatCompactAmount } from "@/util/number";
import type { MovementMode } from "@/types/map/MovementMode";
import { MOVEMENT_MODE_PRESENTATION } from "./movementMode/movementModes";
import { formatMovementPoints } from "../util/formatMovementPoints";

export interface ForceSelectionToolbarTile {
  x: number;
  y: number;
  /**
   * The units to offer, one button each, with a border around those of a Force of several. Only ever the player's own — the caller
   * filters by ownership before building this, so an enemy force sharing the tile is drawn on the map but never selectable here.
   */
  forces: ObservedForceTile[];
}

export interface ForceSelectionToolbarProps {
  visible: boolean;
  tile: ForceSelectionToolbarTile | null;

  /**
   * Every force currently selected. A set rather than a single id because the bar is a multi-select: several
   * entries can be pressed at once, and an order taken from the action toolbar applies to all of them.
   */
  selectedForceIds?: ReadonlySet<number>;
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;

  /**
   * Template names, for the hover tooltip. The template's name ("Settler"), not a name for the individual unit —
   * `UnitInstance.Name` exists for that but nothing sets one yet.
   */
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;

  /** The Movement Mode of each unit, drawn once for each Force. One that is missing draws nothing. */
  movementModeByForceId?: ReadonlyMap<number, MovementMode>;

  /**
   * Reports a click on a unit, which stands for its whole Command, and whether it was modified.
   *
   * `append` is true for a ctrl (or ⌘) click. What that *means* is the caller's decision — the bar reports the
   * gesture, not the intent — but it is what turns the click into "add this force to the selection, or take it
   * out again" rather than "select only this force".
   */
  onSelect: (force: ObservedForceTile, append: boolean) => void;
}

/**
 * Describes a force's remaining movement as a fraction of a full turn, or null when we aren't told.
 *
 * Null for forces the player doesn't own — the API masks the numbers rather than reveal how far an enemy could still
 * travel — and the caller renders nothing at all in that case rather than inventing a figure.
 */
function describeMovement(force: ObservedForceTile): string | null {
  if (force.campaignMovementRemaining == null || force.campaignMovementPoints == null) return null;

  return `${formatMovementPoints(force.campaignMovementRemaining)} / ${formatMovementPoints(force.campaignMovementPoints)}`;
}

/**
 * Describes the settlement a force is building: `Building Village 700/1.2k (1 turn)` when compact, as the tile toolbar abbreviates, or
 * `Building Village 700/1,200 (1 turn)` in full.
 */
function describeBuilding(building: ForceBuildingProgress, compact: boolean): string {
  // Rounded down, so a build never reads as finished before it is.
  const progress = Math.floor(building.buildPointsProgress);
  const required = building.buildPointsRequired;
  const compactProgress = formatCompactAmount(progress);
  const compactRequired = formatCompactAmount(required);

  // Abbreviating can collapse an unfinished build onto its total ("1.2k/1.2k"), so that case falls back to the full figures.
  const isCompact = compact && (progress >= required || compactProgress !== compactRequired);
  const progressText = isCompact ? compactProgress : progress.toLocaleString("en-US");
  const requiredText = isCompact ? compactRequired : required.toLocaleString("en-US");
  const turns = `${building.turnsToComplete.toLocaleString("en-US")} turn${building.turnsToComplete === 1 ? "" : "s"}`;

  return `Building ${building.tier} ${progressText}/${requiredText} (${turns})`;
}

/** The line under a force's strength: what it is building, or else what movement it has left. Null when we aren't told. */
function describeStatus(force: ObservedForceTile): string | null {
  if (force.building != null) {
    return describeBuilding(force.building, true);
  }

  const movement = describeMovement(force);

  return movement == null ? null : `${movement} MP`;
}

/** The accessible name for a unit's button, or for the group around a Force of several. */
function buildForceLabel(force: ObservedForceTile, name: string, modeLabel: string | undefined): string {
  const movement = describeMovement(force);
  const movementSuffix = movement == null ? "" : `, ${movement} movement points`;
  const statusSuffix = force.building == null ? movementSuffix : `, ${describeBuilding(force.building, false)}`;

  return `${name} — ${force.healthyTroops} healthy, ${force.injuredTroops} injured${statusSuffix}${modeLabel == null ? "" : `, ${modeLabel}`}`;
}

/**
 * The bar of the player's forces on the selected tile, docked under the context action toolbar. Clicking a force
 * selects it and ctrl+clicking adds or removes one; that is the whole selection mechanism, replacing the modal
 * this used to be.
 */
export default function ForceSelectionToolbar({
  visible,
  tile,
  selectedForceIds,
  unitImageSrcByUnitTemplateId,
  unitNameByUnitTemplateId,
  movementModeByForceId,
  onSelect,
}: ForceSelectionToolbarProps) {
  const selectedEntryRef = useRef<HTMLDivElement | null>(null);

  // The bar scrolls horizontally, and the selection is usually set by clicking the tile rather than the bar, so the
  // highlighted entry can easily start out of view. "nearest" scrolls only when it actually is, and never moves the
  // page. Optional-called because jsdom doesn't implement scrollIntoView.
  //
  // The ref is on the first selected entry in render order, not on every one — the scroll matters when the
  // selection was set by clicking the *tile*, where there is exactly one. A player ctrl+clicking is already
  // looking at the bar. The key is joined so the effect re-runs when the selection changes rather than on every
  // render, which a raw Set identity would cause.
  const selectionKey = selectedForceIds == null ? "" : [...selectedForceIds].sort((a, b) => a - b).join(",");

  useEffect(() => {
    selectedEntryRef.current?.scrollIntoView?.({ block: "nearest", inline: "nearest" });
  }, [selectionKey]);

  if (!visible || tile == null || tile.forces.length === 0) return null;

  // Forces that can still act come first, so a scrolling bar shows the useful ones without the player hunting.
  // The id tiebreak is what makes the order stable: tile.forces arrives in whatever order the query returned it,
  // and without a second key the buttons would shuffle under the cursor on every refetch. Ordering does shift as
  // forces spend their movement during a turn — that is the point of the first key.
  const orderedForces = groupUnitsIntoForces(tile.forces).sort(
    (a, b) => Number(b.hasCampaignMovementRemaining) - Number(a.hasCampaignMovementRemaining) || a.id - b.id,
  );

  // The scroll ref lands on the first selected entry in display order.
  const scrollTargetForceId = orderedForces.find((force) => selectedForceIds?.has(force.id))?.id;

  return (
    <div className="force-selection-toolbar" aria-label="Force selection toolbar">
      {orderedForces.map((force) => {
        const isSelected = selectedForceIds?.has(force.id) ?? false;
        const isScrollTarget = force.id === scrollTargetForceId;
        const units = tile.forces
          .filter((unit) => isSameForce(unit, force))
          .sort((a, b) => b.healthyTroops - a.healthyTroops || a.id - b.id);
        const hasBorder = units.length > 1;
        const mode = movementModeByForceId?.get(force.id);
        const modePresentation = mode == null ? undefined : MOVEMENT_MODE_PRESENTATION[mode];

        return (
          <div
            key={force.commandId}
            className={`force-selection-toolbar__group${hasBorder ? " force-selection-toolbar__group--command" : ""}`}
            role={hasBorder ? "group" : undefined}
            aria-label={hasBorder ? buildForceLabel(force, force.forceName, modePresentation?.label) : undefined}
            ref={isScrollTarget ? selectedEntryRef : undefined}>
            {modePresentation != null && (
              <span className="force-selection-toolbar__mode" aria-hidden="true">
                {modePresentation.icon}
              </span>
            )}
            {units.map((unit) => {
              const status = describeStatus(unit);

              return (
                <div key={unit.id} className="force-selection-toolbar__force">
                  {/* Tooltip renders its children bare when content is empty, so a template whose name hasn't
                      arrived (or resolved) simply gets no tooltip rather than an empty bubble. */}
                  <Tooltip content={[unitNameByUnitTemplateId?.get(unit.unitTemplateId), modePresentation?.label].filter(Boolean).join("\n")}>
                    <button
                      type="button"
                      className="force-selection-toolbar__button"
                      aria-pressed={isSelected}
                      // ObservedForce is aria-hidden and the troop count alone says nothing, so without this the button
                      // has no accessible name at all.
                      aria-label={buildForceLabel(unit, hasBorder ? `Unit #${unit.id}` : force.forceName, modePresentation?.label)}
                      // metaKey as well as ctrlKey: on macOS ctrl+click is the system context-menu gesture, so ⌘ is what
                      // a Mac player will reach for. Both are read here rather than in the hook so the DOM event stays
                      // inside the presenter.
                      onClick={(event) => onSelect(unit, event.ctrlKey || event.metaKey)}>
                      {/* ObservedForce is absolutely positioned within its parent, so this span has to be sized and
                          relative. Sized to a map tile, and from the same constant the grid uses: ObservedForce insets
                          and scales itself from whatever box it is given, so making that box a tile is what makes the
                          unit render here at exactly the size it does on the map — and keeps it that way if the tile
                          size ever changes. The spent modifier fades it — and only it, so the count stays legible.
                          Read from the Force, since one spent unit holds its whole Command in place. */}
                      <span
                        style={{ width: TILE_SIZE_PX, height: TILE_SIZE_PX }}
                        className={[
                          "force-selection-toolbar__marker",
                          force.hasCampaignMovementRemaining ? "" : "force-selection-toolbar__marker--spent",
                        ]
                          .filter(Boolean)
                          .join(" ")}>
                        {/* isSelected is deliberately not passed. It draws the map's yellow corner brackets,
                            which earn their place picking a unit out of a crowded grid but are noise on a tile sitting
                            in a row of tiles — the button's own border and tint already say which entry is selected. */}
                        <ObservedForce
                          force={unit}
                          unitInstanceCount={1}
                          unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
                        />
                      </span>

                      <span className="force-selection-toolbar__troops">{unit.healthyTroops + unit.injuredTroops}</span>

                      {/* Omitted entirely when masked, rather than shown as a dash or a zero: for a force we don't own, how
                          far it can still go is something we were deliberately not told. Already in the button's accessible
                          name above, so this span is decorative. */}
                      {status != null && (
                        <span className="force-selection-toolbar__status" aria-hidden="true">
                          {status}
                        </span>
                      )}
                    </button>
                  </Tooltip>
                </div>
              );
            })}
          </div>
        );
      })}
    </div>
  );
}
