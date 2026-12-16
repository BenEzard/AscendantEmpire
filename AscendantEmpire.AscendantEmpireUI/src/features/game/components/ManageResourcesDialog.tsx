import { useState, type DragEvent, type KeyboardEvent, type ReactNode } from "react";
import { Button, Modal } from "@/components/ui";
import AssetIconImage from "@/components/assets/AssetIconImage";
import CapacityBar from "@/components/ui/CapacityBar";
import type { Color } from "@/components/ui/colorpicker/colorTypes";
import Tooltip from "@/components/ui/Tooltip";
import ForceHealthBar from "@/features/map/components/ForceHealthBar";
import { formatMovementPoints } from "../util/formatMovementPoints";
import {
  buildPlan,
  canPickUp,
  createCargoState,
  hasChanges,
  moveCargo,
  receivableAt,
  reduceCargo,
  spendsTurn,
  usedCapacity,
  type AssetStack,
  type CargoForceState,
  type CargoLocation,
  type CargoState,
  type TakeResourcesForce,
  type TakeResourcesPlan,
  type TileAssetStack,
} from "./takeResourcesCargo";

const ASSET_ICON_SIZE = 32;
// Every tile, the empty drop slot included, takes the same box whether it holds a label or an input.
const ASSET_TILE_SIZE_CLASS = "h-16 w-16 shrink-0";
const FORCE_IMAGE_SIZE = 48;
const CARGO_FILL_COLOR: Color = { value: "#0284c7", description: "Carried" };

export interface ManageResourcesDialogProps {
  show: boolean;

  /** Every Asset the tile offers, with the player's own figure for each. */
  tileAssets: readonly TileAssetStack[];

  /** The selected Forces on the tile. */
  forces: readonly TakeResourcesForce[];

  /** Whether what is given up here goes into the player's own Settlement's store, which turns the Drop target into Deposit. */
  dropsIntoSettlement?: boolean;

  /** Whether the tile and the holds are still being read, which is what the dialog opens on. */
  isLoading?: boolean;

  /** Why they could not be read, shown in place of the panels. */
  errorMessage?: string | undefined;

  onClose: () => void;

  onConfirm: (plan: TakeResourcesPlan) => void;
}

interface DragSource {
  from: CargoLocation;
  assetId: number;
}

/**
 * Moves Assets between the tile and the selected Forces, and between the Forces themselves.
 *
 * Nothing costs anything until Confirm: the plan says which Forces finish holding more than they started with, and those spend their turn.
 */
export default function ManageResourcesDialog({
  show,
  tileAssets,
  forces,
  dropsIntoSettlement = false,
  isLoading,
  errorMessage,
  onClose,
  onConfirm,
}: ManageResourcesDialogProps) {
  const [cargo, setCargo] = useState<CargoState>(() => createCargoState(tileAssets, forces));
  const [dragSource, setDragSource] = useState<DragSource | null>(null);

  // Re-seeded on open, and when the tile or Forces change under an open dialog. Adjusted during render; starts from closed so a dialog
  // mounted open seeds too.
  const [seenInputs, setSeenInputs] = useState({ show: false, tileAssets, forces });
  if (seenInputs.show !== show || seenInputs.tileAssets !== tileAssets || seenInputs.forces !== forces) {
    setSeenInputs({ show, tileAssets, forces });
    if (show) {
      setCargo(createCargoState(tileAssets, forces));
      setDragSource(null);
    }
  }

  const startDrag = (event: DragEvent, from: CargoLocation, assetId: number) => {
    // Firefox starts no drag without data, though the source itself is held in state.
    event.dataTransfer?.setData("text/plain", String(assetId));

    if (event.dataTransfer != null) {
      event.dataTransfer.effectAllowed = "move";
    }

    setDragSource({ from, assetId });
  };

  const canDropAt = (to: CargoLocation) => dragSource != null && receivableAt(cargo, forces, to, dragSource.assetId) > 0;

  const allowDropAt = (event: DragEvent, to: CargoLocation) => {
    if (canDropAt(to)) {
      event.preventDefault();
    }
  };

  const dropAt = (event: DragEvent, to: CargoLocation) => {
    event.preventDefault();

    if (dragSource != null) {
      setCargo((current) => moveCargo(current, forces, dragSource.from, to, dragSource.assetId));
    }

    setDragSource(null);
  };

  const isChanged = hasChanges(cargo, forces);

  return (
    <Modal
      open={show}
      title="Manage Cargo"
      onClose={onClose}
      size="xl"
      panelClassName="thick-border-modal"
      footer={
        <div className="flex w-full gap-2">
          <Button
            variant="outline-secondary"
            className="mr-auto"
            onClick={() => setCargo(createCargoState(tileAssets, forces))}
            disabled={!isChanged}>
            Reset
          </Button>
          <Button variant="outline-secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button variant="primary" onClick={() => onConfirm(buildPlan(cargo, forces))} disabled={!isChanged}>
            Confirm
          </Button>
        </div>
      }>
      <p className="mb-2 text-sm text-slate-600">
        Drag resources between Forces to redistribute. Adjust quantities carried by editing the number. Forces taking resources will use their
        remaining movement points. A tilde marks an estimate, so a patch may hold less than it looks. Anything a Force gives up that no other Force
        takes is left on the tile, or stored in your settlement if this is its territory.
      </p>

      {errorMessage != null ? (
        <p className="flex h-[26rem] items-center justify-center rounded-md border border-slate-200 text-sm text-rose-700">{errorMessage}</p>
      ) : isLoading ? (
        <p className="flex h-[26rem] items-center justify-center rounded-md border border-slate-200 text-sm text-slate-500">Reading the tile…</p>
      ) : (
        <div className="flex h-[26rem] rounded-md border border-slate-200">
          <AvailablePanel
            available={cargo.available}
            dropLabel={dropsIntoSettlement ? "Deposit" : "Drop"}
            isDropActive={dragSource?.from.kind === "force"}
            onDragStart={(event, assetId) => startDrag(event, { kind: "available" }, assetId)}
            onDragEnd={() => setDragSource(null)}
            onDragOver={(event) => allowDropAt(event, { kind: "available" })}
            onDrop={(event) => dropAt(event, { kind: "available" })}
          />

          <div className="flex min-w-0 flex-1 gap-2 overflow-x-auto p-2" aria-label="Selected Forces">
            {forces.map((force) => {
              const location: CargoLocation = { kind: "force", forceId: force.forceId };
              const current = cargo.forces.find((candidate) => candidate.forceId === force.forceId) ?? { forceId: force.forceId, carrying: [] };

              return (
                <ForcePanel
                  key={force.forceId}
                  force={force}
                  current={current}
                  onDragStart={(event, assetId) => startDrag(event, location, assetId)}
                  onDragEnd={() => setDragSource(null)}
                  onDragOver={(event) => allowDropAt(event, location)}
                  onDrop={(event) => dropAt(event, location)}
                  onReduce={(assetId, quantity) => setCargo((state) => reduceCargo(state, force.forceId, assetId, quantity))}
                />
              );
            })}
          </div>
        </div>
      )}
    </Modal>
  );
}

function formatQuantity(stack: TileAssetStack): string {
  return stack.isEstimate ? `~${stack.quantity}` : String(stack.quantity);
}

interface DropHandlers {
  onDragStart: (event: DragEvent, assetId: number) => void;
  onDragEnd: () => void;
  onDragOver: (event: DragEvent) => void;
  onDrop: (event: DragEvent) => void;
}

interface AvailablePanelProps extends DropHandlers {
  available: readonly TileAssetStack[];
  dropLabel: string;
  isDropActive: boolean;
}

function AvailablePanel({ available, dropLabel, isDropActive, onDragStart, onDragEnd, onDragOver, onDrop }: AvailablePanelProps) {
  return (
    <div
      role="group"
      aria-label="Available"
      className="flex min-h-0 w-1/5 shrink-0 flex-col border-r border-slate-200 p-2"
      onDragOver={onDragOver}
      onDrop={onDrop}>
      <div className="mb-2 text-center text-sm font-medium">Available</div>

      <div className="flex min-h-0 flex-1 flex-wrap content-start justify-center gap-1 overflow-y-auto">
        {available.length === 0 ? (
          <p className="text-center text-xs text-slate-400">Nothing left here.</p>
        ) : (
          available.map((stack) => (
            <AssetTile key={stack.assetId} stack={stack} onDragStart={(event) => onDragStart(event, stack.assetId)} onDragEnd={onDragEnd}>
              <span className="text-xs tabular-nums text-slate-600">{formatQuantity(stack)}</span>
            </AssetTile>
          ))
        )}
      </div>

      <div className="mt-2 flex gap-2">
        {/* No handlers of its own: the panel around it already takes a drop as a return to Available. */}
        <div
          role="group"
          aria-label={dropLabel}
          data-testid="drop-zone"
          className={[
            "flex-1 rounded-md border-2 border-dashed py-3 text-center text-sm",
            isDropActive ? "border-sky-600 bg-sky-50 text-sky-700" : "border-slate-300 text-slate-500",
          ].join(" ")}>
          {dropLabel}
        </div>

        {/* Stops the drag reaching the panel and never accepts it, so a release here changes nothing until destroying is built. */}
        <div
          role="group"
          aria-label="Destroy"
          aria-disabled="true"
          data-testid="destroy-zone"
          className="flex-1 rounded-md border-2 border-dashed border-slate-200 py-3 text-center text-sm text-slate-300"
          onDragOver={(event) => event.stopPropagation()}
          onDrop={(event) => event.stopPropagation()}>
          Destroy
        </div>
      </div>
    </div>
  );
}

interface AssetTileProps {
  stack: AssetStack;
  onDragStart: (event: DragEvent) => void;
  onDragEnd: () => void;
  children: ReactNode;
}

function AssetTile({ stack, onDragStart, onDragEnd, children }: AssetTileProps) {
  return (
    // The whole tile is the handle, not just the icon: a 32px image inside a 4rem box is a small target for a gesture the dialog is built around.
    <div
      draggable
      aria-label={stack.displayName}
      className={`${ASSET_TILE_SIZE_CLASS} flex cursor-grab flex-col items-center justify-between rounded-md border border-slate-300 bg-white p-1`}
      onDragStart={onDragStart}
      onDragEnd={onDragEnd}>
      <Tooltip content={stack.displayName}>
        <AssetIconImage iconPath={stack.iconPath} size={ASSET_ICON_SIZE} />
      </Tooltip>
      {children}
    </div>
  );
}

/**
 * What the Force's wounded have cost its capacity, or nothing to say when it has none.
 *
 * The per-individual figure comes from the server rather than being divided out of the capacity, which would read as zero for a Force of nothing but wounded
 * — the very case the player most needs explained.
 */
function describeInjuredCapacityLoss(force: TakeResourcesForce): string | undefined {
  const lost = force.injuredIndividuals * force.capacityPerIndividual;

  // `lost > 0` rather than a check for zero, so a figure an older server did not send reads as nothing to explain instead of as "-NaN".
  if (!(lost > 0)) {
    return undefined;
  }

  return `-${Math.round(lost * 100) / 100} carrying capacity due to injured`;
}

interface ForcePanelProps extends DropHandlers {
  force: TakeResourcesForce;
  current: CargoForceState;
  onReduce: (assetId: number, quantity: number) => void;
}

function ForcePanel({ force, current, onDragStart, onDragEnd, onDragOver, onDrop, onReduce }: ForcePanelProps) {
  const used = usedCapacity(current.carrying);
  const free = Math.max(0, force.capacity - used);
  const hasNoTurn = force.turnRemaining <= 0;
  const willSpendTurn = spendsTurn(force, current);

  // Sized by weight, since that is what the capacity is measured in: ten logs fill a bar a hundred berries would barely mark.
  const segments = current.carrying.map((stack) => ({
    unitWidth: stack.quantity * stack.carryingWeight,
    tooltip: `${stack.displayName}: ${stack.quantity}`,
  }));

  return (
    <div
      role="group"
      aria-label={force.displayName}
      className={[
        "flex w-52 shrink-0 flex-col items-center overflow-y-auto rounded-md border-2 p-2",
        hasNoTurn ? "border-slate-300 opacity-60 grayscale" : "border-sky-700",
      ].join(" ")}
      onDragOver={onDragOver}
      onDrop={onDrop}>
      <div className="flex w-full items-center gap-2">
        <div className="flex shrink-0 flex-col items-center" style={{ width: FORCE_IMAGE_SIZE }}>
          <ForceHealthBar healthy={force.healthyIndividuals} injured={force.injuredIndividuals} initialStrength={force.initialStrength} />

          <Tooltip content={force.displayName}>
            {force.imageSrc != null ? (
              // Inline size and object-contain, since the preflight's `height: auto` lets each image's own proportions win over the attributes.
              <img
                src={force.imageSrc}
                alt={force.displayName}
                className="shrink-0 object-contain"
                style={{ width: FORCE_IMAGE_SIZE, height: FORCE_IMAGE_SIZE }}
                draggable={false}
              />
            ) : (
              <span className="flex items-center justify-center text-xs" style={{ width: FORCE_IMAGE_SIZE, height: FORCE_IMAGE_SIZE }}>
                {force.displayName}
              </span>
            )}
          </Tooltip>
        </div>

        <div className="min-w-0 text-xs leading-snug tabular-nums text-slate-700">
          <div>
            Troops: {force.healthyIndividuals} / {force.injuredIndividuals}
          </div>
          <div>
            Movement: {formatMovementPoints(force.movementRemaining)} / {formatMovementPoints(force.movementPoints)}
          </div>
        </div>
      </div>

      <div className="mt-2 w-full">
        <CapacityBar segments={segments} defaultFillColor={CARGO_FILL_COLOR} totalUnits={force.capacity} remainderTooltip={`${free} free`} />

        {/* Tooltipped only where the wounded have actually cost the Force something, so a Force at full strength carries no explanation it does not need. */}
        {/* Full width even when the tooltip wraps it, so a Force with wounded centres its figure exactly like one without. */}
        <Tooltip content={describeInjuredCapacityLoss(force)} className="w-full justify-center">
          <div className="mt-0.5 text-center text-xs tabular-nums text-slate-600">
            {used} / {force.capacity}
          </div>
        </Tooltip>
      </div>

      {willSpendTurn ? <div className="text-xs font-medium text-amber-700">Uses its turn</div> : null}

      {/* A fixed two-column grid, so the drop slot lines up under the tiles rather than centring on a row of its own. */}
      <div className="mt-2 grid grid-cols-[repeat(2,4rem)] justify-center gap-1">
        {current.carrying.map((stack) => (
          <AssetTile key={stack.assetId} stack={stack} onDragStart={(event) => onDragStart(event, stack.assetId)} onDragEnd={onDragEnd}>
            <CargoQuantityField stack={stack} forceName={force.displayName} onReduce={(quantity) => onReduce(stack.assetId, quantity)} />
          </AssetTile>
        ))}

        {hasNoTurn ? null : canPickUp(force) && free > 0 ? (
          <div
            aria-hidden
            data-testid="cargo-placeholder"
            className={`${ASSET_TILE_SIZE_CLASS} rounded-md border-2 border-dashed border-slate-300`}
          />
        ) : null}
      </div>

      {/* Said in words, because each of these leaves the panel with no drop slot and an empty grid explains nothing. */}
      {hasNoTurn ? (
        <p className="mt-2 text-center text-xs text-slate-500">No turns remaining</p>
      ) : force.capacity <= 0 ? (
        <p className="mt-2 text-center text-xs text-slate-500">No carrying capacity</p>
      ) : !canPickUp(force) ? (
        <p className="mt-2 text-center text-xs text-slate-500">Needs a full turn to pick up</p>
      ) : free <= 0 ? (
        <p className="mt-2 text-center text-xs text-slate-500">At carrying capacity</p>
      ) : null}
    </div>
  );
}

interface CargoQuantityFieldProps {
  stack: AssetStack;
  forceName: string;
  onReduce: (quantity: number) => void;
}

/** Commits on blur or Enter, since a down-only figure cannot be typed digit by digit. */
function CargoQuantityField({ stack, forceName, onReduce }: CargoQuantityFieldProps) {
  const [draft, setDraft] = useState(String(stack.quantity));

  const [seenQuantity, setSeenQuantity] = useState(stack.quantity);
  if (stack.quantity !== seenQuantity) {
    setSeenQuantity(stack.quantity);
    setDraft(String(stack.quantity));
  }

  const commit = () => {
    const parsed = Number(draft);

    if (draft.trim() === "" || Number.isNaN(parsed) || parsed >= stack.quantity) {
      setDraft(String(stack.quantity));
      return;
    }

    onReduce(parsed);
  };

  const handleKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === "Enter") {
      commit();
    } else if (event.key === "Escape") {
      setDraft(String(stack.quantity));
    }
  };

  return (
    <input
      type="number"
      min={0}
      max={stack.quantity}
      step={1}
      aria-label={`${stack.displayName} carried by ${forceName}`}
      // Firefox will not let a caret be dragged through a field inside a draggable ancestor unless the field opts out of being a drag source itself.
      draggable={false}
      className="w-full rounded border border-slate-300 px-1 text-center text-xs tabular-nums [appearance:textfield] [&::-webkit-inner-spin-button]:appearance-none [&::-webkit-outer-spin-button]:appearance-none"
      value={draft}
      onChange={(event) => setDraft(event.target.value)}
      onBlur={commit}
      onKeyDown={handleKeyDown}
    />
  );
}
