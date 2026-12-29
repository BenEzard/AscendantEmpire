import type { DragEvent } from "react";
import { FaGripVertical } from "react-icons/fa6";

import { Tooltip } from "@/components/ui";
import BattleTilePreview from "@/features/game/components/battleMap/BattleTilePreview";

import type { ResultingForce } from "./splitFormationsModel";
import {
  SPLIT_LOCATIONS,
  isClosedToAll,
  locationRefusals,
  splitLocationName,
  splitLocationPosition,
  unitIdsOf,
  type Placements,
  type SplitGround,
  type SplitLocation,
} from "./splitLocations";

const TILE_SIZE_PX = 72;

export interface SplitLocationsPanelProps {
  forces: readonly ResultingForce[];
  placements: Placements;
  ground: SplitGround;
  draggedForceId: number | null;
  isLocked: boolean;
  onDragStart: (forceId: number) => void;
  onDragEnd: () => void;
  onDrop: (location: SplitLocation) => void;
}

/** The tile a Force stands on and those around it, onto which the parts it is split into are dragged. */
export default function SplitLocationsPanel({ forces, placements, ground, draggedForceId, isLocked, onDragStart, onDragEnd, onDrop }: SplitLocationsPanelProps) {
  const allUnitIds = forces.flatMap(unitIdsOf);
  const draggedForce = forces.find((force) => force.id === draggedForceId);

  return (
    <div role="group" aria-label="Available split locations" className="rounded-md border border-slate-300 p-2">
      <div className="mb-1 text-sm font-semibold">Available split locations</div>
      <div className="flex gap-3 overflow-x-auto pb-1">
        {SPLIT_LOCATIONS.map((location) => {
          const name = splitLocationName(location);
          const refusals = locationRefusals(location, draggedForce == null ? allUnitIds : unitIdsOf(draggedForce), ground);
          const isClosed = draggedForce == null ? isClosedToAll(location, allUnitIds, ground) : refusals.length > 0;
          const canAcceptDrop = draggedForce != null && !isClosed;
          const placedIndex = forces.findIndex((force) => placements.get(force.id) === location);

          return (
            <div
              key={location}
              role="group"
              aria-label={name}
              aria-disabled={isClosed}
              className="flex shrink-0 grow flex-col items-center gap-1"
              onDragOver={(event) => {
                if (canAcceptDrop) {
                  // Marks the tile as somewhere a drop may land.
                  event.preventDefault();
                }
              }}
              onDrop={(event) => {
                event.preventDefault();

                if (canAcceptDrop) {
                  onDrop(location);
                }

                onDragEnd();
              }}>
              <span className="text-xs text-slate-600">{name}</span>
              <div className={`relative border-2 ${canAcceptDrop ? "border-dashed border-sky-400" : "border-transparent"}`}>
                <Tooltip content={refusals.length > 0 ? refusals.join("\n") : undefined} className={isClosed ? "cursor-not-allowed" : undefined}>
                  <div className={isClosed ? "opacity-40" : undefined}>
                    <BattleTilePreview position={splitLocationPosition(location, ground.origin)} tiles={ground.tiles} biomes={ground.biomes} sizePx={TILE_SIZE_PX} />
                  </div>
                </Tooltip>
                {/* Outside the tooltip, which would replace it as its content came and went, and so end a drag. */}
                {placedIndex >= 0 ? (
                  <ForceHandle
                    label={`Force ${placedIndex + 1}`}
                    className="absolute inset-x-1 bottom-1 justify-center"
                    isLocked={isLocked}
                    onDragStart={() => onDragStart(forces[placedIndex].id)}
                    onDragEnd={onDragEnd}
                  />
                ) : null}
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}

export interface ForceHandleProps {
  label: string;
  className?: string;
  isLocked: boolean;
  onDragStart: () => void;
  onDragEnd: () => void;
}

/** What the player drags to put a whole part on a tile. */
export function ForceHandle({ label, className, isLocked, onDragStart, onDragEnd }: ForceHandleProps) {
  return (
    <div
      className={`flex items-center rounded border border-sky-500 bg-sky-50 px-1.5 py-0.5 text-xs font-semibold text-sky-900 ${isLocked ? "" : "cursor-grab active:cursor-grabbing"} ${className ?? ""}`}
      draggable={!isLocked}
      onDragStart={(event: DragEvent) => {
        // Firefox starts no drag without a payload.
        event.dataTransfer.setData("text/plain", label);
        event.dataTransfer.effectAllowed = "move";
        onDragStart();
      }}
      onDragEnd={onDragEnd}>
      <FaGripVertical aria-hidden className="mr-1 text-sky-500" />
      {label}
    </div>
  );
}
