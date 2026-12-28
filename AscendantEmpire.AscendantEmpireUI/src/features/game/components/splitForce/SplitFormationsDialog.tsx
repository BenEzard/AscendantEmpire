import { Fragment, useMemo, useRef, useState, type ReactNode } from "react";
import { FaPlus } from "react-icons/fa6";

import { Alert, Button, Modal, dialogTitle } from "@/components/ui";
import { useSplitFormationsMutation } from "@/features/game/hooks/useSplitForce";
import type { ObservedForceTile } from "@/features/map/components/TileTypes";
import FormationTree from "@/features/settlements/components/forces/FormationTree";
import type { ForceOrganisation } from "@/features/settlements/components/forces/forceOrganisation";
import {
  COMMAND_PATH,
  INITIAL_COLLAPSE_STATE,
  buildCommandTree,
  buildForceNode,
  childPath,
  type CollapseState,
  type HierarchyForce,
} from "@/features/settlements/components/forces/hierarchyTree";
import type { UnlockedUnitTemplate } from "@/features/settlements/components/forces/unitTemplates";

import { createDivision, cutOut, joinForces, moveTo, pieceTroops, toSplitGroups, type Division, type ResultingForce } from "./splitFormationsModel";

/** A unit of the Force being split, with what is needed to draw and divide it. */
export interface DivisibleUnit {
  unit: ObservedForceTile;
  template: UnlockedUnitTemplate;
  organisation: ForceOrganisation;
}

export interface SplitFormationsDialogProps {
  /** Every unit of the Force. */
  units: readonly DivisibleUnit[];
  gameId: number | undefined;
  playerId: number | undefined;
  onClose: () => void;
  /** Called once the split has happened, with a message to tell the player so. */
  onSplit: (message: string) => void;
}

const DIALOG_WIDTH_PX = 1400;

/** Divides a Command, or a commissioned unit, by cutting its tree of formations into several. Nothing is sent until the player confirms. */
export default function SplitFormationsDialog({ units, gameId, playerId, onClose, onSplit }: SplitFormationsDialogProps) {
  const [division, setDivision] = useState(() => createInitialDivision(units));
  const [collapseByForceId, setCollapseByForceId] = useState<ReadonlyMap<number, CollapseState>>(new Map());
  const [dragged, setDragged] = useState<{ pieceId: number; size: number } | null>(null);
  const [dragOverForceId, setDragOverForceId] = useState<number | null>(null);
  const treesRef = useRef<HTMLDivElement>(null);

  const troopsByPieceId = useMemo(() => pieceTroops(division), [division]);

  const splitMutation = useSplitFormationsMutation(gameId, playerId, ({ groups }) => {
    onSplit(`Force split into ${groups.length} forces.`);
    onClose();
  });

  const { forces } = division;
  const isLocked = splitMutation.isPending;
  const emptyPiece = forces.flatMap((force) => force.pieces).find((piece) => troopsByPieceId.get(piece.id)?.troops === 0);
  const emptiedUnit = units.find(({ unit }) => unit.id === emptyPiece?.unitInstanceId);

  function change(next: Division) {
    setDivision(next);
    // The refusal was about the division as it was sent.
    splitMutation.reset();
    // The button just pressed may be gone, and focus would fall out of the dialog with it.
    treesRef.current?.focus();
  }

  function endDrag() {
    setDragged(null);
    setDragOverForceId(null);
  }

  /** Escape, the backdrop and the close button all come through here, and closing mid-split would hide a refusal. */
  function closeUnlessSplitting() {
    if (!isLocked) {
      onClose();
    }
  }

  function submit() {
    splitMutation.mutate({ unitInstanceIds: units.map(({ unit }) => unit.id), groups: toSplitGroups(division) });
  }

  function toHierarchyForces({ pieces }: ResultingForce): HierarchyForce[] {
    return pieces.flatMap((piece) => {
      const owner = units.find(({ unit }) => unit.id === piece.unitInstanceId);

      return owner == null
        ? []
        : [{ id: piece.id, template: owner.template, organisation: owner.organisation, troops: piece.size, current: troopsByPieceId.get(piece.id) }];
    });
  }

  function renderTree(force: ResultingForce, label: string): ReactNode {
    const hierarchyForces = toHierarchyForces(force);
    const root = hierarchyForces.length === 1 ? buildForceNode(hierarchyForces[0]) : buildCommandTree(hierarchyForces);

    return (
      <FormationTree
        root={root}
        // A unit by itself keeps the path it would have in a Command, so its branches stay as they were.
        rootPath={root.forceId == null ? COMMAND_PATH : childPath(COMMAND_PATH, root, 0)}
        label={`${label} formations`}
        collapse={collapseByForceId.get(force.id) ?? INITIAL_COLLAPSE_STATE}
        onCollapseChange={(collapse) => setCollapseByForceId((current) => new Map(current).set(force.id, collapse))}
        editing={
          isLocked
            ? undefined
            : {
                onCut: (pieceId, size) => change(cutOut(division, pieceId, size)),
                onDragStart: (pieceId, size) => setDragged({ pieceId, size }),
                onDragEnd: endDrag,
              }
        }
      />
    );
  }

  return (
    <Modal
      open
      title={dialogTitle("Split Force", units.length === 1 ? units[0].template.displayName : "Command")}
      onClose={closeUnlessSplitting}
      width={DIALOG_WIDTH_PX}
      panelClassName="thick-border-modal"
      footer={
        <div className="flex justify-end gap-2">
          <Button variant="outline-secondary" onClick={onClose} disabled={isLocked}>
            Cancel
          </Button>
          <Button variant="primary" onClick={submit} disabled={forces.length < 2 || emptyPiece != null || isLocked}>
            {isLocked ? "Splitting…" : forces.length < 2 ? "Split" : `Split into ${forces.length} forces`}
          </Button>
        </div>
      }>
      <div className="flex flex-col gap-3">
        <div className="flex flex-col gap-1 text-sm text-slate-600">
          <div>Click the line above a unit or formation to cut it out, drag one onto another force to move it there, or press a plus to join two forces.</div>
          <div>Splitting the force will use all movement points for this turn.</div>
        </div>

        <div ref={treesRef} tabIndex={-1} className="flex items-stretch overflow-auto outline-none" style={{ maxHeight: "min(640px, calc(100vh - 18rem))" }}>
          {forces.map((force, index) => {
            const label = `Force ${index + 1}`;
            const previous = forces[index - 1];
            const canAcceptDrop = dragged != null && !force.pieces.some((piece) => piece.id === dragged.pieceId);

            return (
              <Fragment key={force.id}>
                {previous != null ? (
                  <div className="flex w-6 shrink-0 items-center justify-center">
                    <button
                      type="button"
                      className="flex h-5 w-5 cursor-pointer items-center justify-center rounded-sm text-slate-400 hover:bg-emerald-50 hover:text-emerald-600 focus:outline-none focus-visible:text-emerald-600"
                      aria-label={`Join force ${index} and force ${index + 1}`}
                      title="Join these two forces"
                      disabled={isLocked}
                      onClick={() => change(joinForces(division, previous.id, force.id))}>
                      <FaPlus aria-hidden className="text-xs" />
                    </button>
                  </div>
                ) : null}
                <div
                  role="group"
                  aria-label={label}
                  className={`shrink-0 grow rounded-md border p-2 ${dropTargetClass(canAcceptDrop, dragOverForceId === force.id)}`}
                  onDragOver={(event) => {
                    if (canAcceptDrop) {
                      // Marks the tree as somewhere a drop may land.
                      event.preventDefault();
                      setDragOverForceId(force.id);
                    }
                  }}
                  onDrop={(event) => {
                    event.preventDefault();

                    if (dragged != null && canAcceptDrop) {
                      change(moveTo(division, dragged.pieceId, dragged.size, force.id));
                    }

                    endDrag();
                  }}>
                  {renderTree(force, label)}
                </div>
              </Fragment>
            );
          })}
        </div>

        {emptiedUnit != null ? <Alert variant="warning">Too few of {emptiedUnit.template.displayName}'s troops are left to divide it that way.</Alert> : null}
        {splitMutation.error != null ? <Alert variant="danger">{splitMutation.error.message}</Alert> : null}
      </div>
    </Modal>
  );
}

function createInitialDivision(units: readonly DivisibleUnit[]): Division {
  return createDivision(
    units.map(({ unit, organisation }) => {
      const isUnled = organisation.kind === "unled";

      return {
        unitInstanceId: unit.id,
        isUnled,
        size: isUnled ? unit.healthyTroops + unit.injuredTroops : unit.initialStrength,
        healthy: unit.healthyTroops,
        injured: unit.injuredTroops,
      };
    }),
  );
}

function dropTargetClass(canAcceptDrop: boolean, isDragOver: boolean): string {
  if (!canAcceptDrop) {
    return "border-slate-300";
  }

  return isDragOver ? "border-sky-500 ring-2 ring-sky-200" : "border-dashed border-sky-400";
}
