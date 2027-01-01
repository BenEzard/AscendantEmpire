import { Fragment, useMemo, useRef, useState, type ReactNode } from "react";
import { FaCircleCheck, FaPlus } from "react-icons/fa6";

import { Alert, Button, Modal, dialogTitle } from "@/components/ui";
import { useSetBattleGroupsMutation, useSplitBattleForceMutation } from "@/features/game/hooks/usePlayerBattleMap";
import { useSplitFormationsMutation, useSplitOfficersQuery } from "@/features/game/hooks/useSplitForce";
import type { ObservedForceTile } from "@/features/map/components/TileTypes";
import FormationTree from "@/features/settlements/components/forces/FormationTree";
import { countTroops } from "@/features/settlements/components/forces/commandTroopLimit";
import type { ForceOrganisation } from "@/features/settlements/components/forces/forceOrganisation";
import {
  INITIAL_COLLAPSE_STATE,
  buildCommandTree,
  type CollapseState,
  type HierarchyForce,
  type HierarchyNode,
} from "@/features/settlements/components/forces/hierarchyTree";
import type { UnlockedUnitTemplate } from "@/features/settlements/components/forces/unitTemplates";

import { divideOfficers, type GroupOfficers, type PieceToLead } from "./officerDivision";
import {
  createDivision,
  cutOut,
  joinForces,
  moveTo,
  pieceTroops,
  toBattleGroups,
  toSplitGroups,
  type BattlePiece,
  type Division,
  type ResultingForce,
  type SplitPiece,
} from "./splitFormationsModel";
import SplitLocationsPanel, { ForceHandle } from "./SplitLocationsPanel";
import { MAXIMUM_SPLIT_FORCES, placeForce, resolvePlacements, unitIdsOf, type Placements, type SplitGround, type SplitLocation } from "./splitLocations";

/** What the dialog needs to know of a unit, on either map. */
export type FieldedUnit = Pick<ObservedForceTile, "id" | "unitTemplateId" | "healthyTroops" | "injuredTroops" | "initialStrength">;

/** A unit of the Force being split, with what is needed to draw and divide it. */
export interface DivisibleUnit {
  unit: FieldedUnit;
  template: UnlockedUnitTemplate;
  organisation: ForceOrganisation;
}

export interface SplitFormationsDialogProps {
  /** Every unit of the Force. */
  units: readonly DivisibleUnit[];
  /** The name of the Force, for the title. */
  forceName: string | undefined;
  /** The Command being split on the campaign map, whose officers lead the Forces it becomes. Absent for a split in a battle, which needs no officers. */
  commandId?: number;
  /** What is waiting to be deployed, as it is divided now. When given, the Force is divided for its battle only: it is free, keeps unled units whole, and can be undone. */
  battlePieces?: readonly BattlePiece[];
  /** Given when the Force is already on the battle map. Each unit's `id` is then its id in the battle, and unled units are kept whole. */
  ground?: SplitGround;
  gameId: number | undefined;
  playerId: number | undefined;
  onClose: () => void;
  /** Called once the split has happened, with a message to tell the player so. */
  onSplit?: (message: string) => void;
  /** Called once a split on the battle map has happened, with the battle ids of the part that stayed. */
  onSplitOnMap?: (stayingBattleUnitIds: number[]) => void;
}

const DIALOG_WIDTH_PX = 1400;
const NO_PLACEMENTS: Placements = new Map();

/** Divides a Force by cutting its tree of formations, or of base groups for an unled unit, into several. Nothing is sent until the player confirms. */
export default function SplitFormationsDialog({
  units,
  forceName,
  commandId,
  battlePieces,
  ground,
  gameId,
  playerId,
  onClose,
  onSplit,
  onSplitOnMap,
}: SplitFormationsDialogProps) {
  const [initialDivision] = useState(() => createInitialDivision(units, battlePieces != null || ground != null, battlePieces));
  const [division, setDivision] = useState(initialDivision);
  const [collapseByForceId, setCollapseByForceId] = useState<ReadonlyMap<number, CollapseState>>(new Map());
  const [dragged, setDragged] = useState<{ pieceId: number; size: number } | null>(null);
  const [dragOverForceId, setDragOverForceId] = useState<number | null>(null);
  /** The tile each Force has been dragged onto, on the battle map. */
  const [chosenPlacements, setChosenPlacements] = useState(NO_PLACEMENTS);
  const [draggedForceId, setDraggedForceId] = useState<number | null>(null);
  const treesRef = useRef<HTMLDivElement>(null);
  const isOnCampaignMap = battlePieces == null && ground == null;
  const officersQuery = useSplitOfficersQuery(isOnCampaignMap ? commandId : undefined);

  const troopsByPieceId = useMemo(() => pieceTroops(division), [division]);
  const groupOfficers = useMemo(
    () => (officersQuery.data == null ? undefined : divideOfficers(officersQuery.data, toPiecesToLead(division, units))),
    [officersQuery.data, division, units],
  );

  const splitMutation = useSplitFormationsMutation(gameId, playerId, ({ groups }) => {
    onSplit?.(`Force split into ${groups.length} forces.`);
    onClose();
  });
  const battleGroupsMutation = useSetBattleGroupsMutation(onClose);
  const mapSplitMutation = useSplitBattleForceMutation();

  const isForBattle = battlePieces != null;
  const { isPending: isLocked, error: refusal, reset: clearRefusal } = ground != null ? mapSplitMutation : isForBattle ? battleGroupsMutation : splitMutation;

  const { forces } = division;
  // Checked on every render, because the map can be fetched again while the dialog is open.
  const placements = ground == null ? NO_PLACEMENTS : resolvePlacements(chosenPlacements, forces, ground);
  const isUnplaced = ground != null && placements.size < forces.length;
  const isAwaitingOfficers = isOnCampaignMap && (groupOfficers == null || groupOfficers.some(({ isLeaderless }) => isLeaderless));
  const hasNothingToSend = isForBattle ? division === initialDivision : forces.length < 2;
  const emptyPiece = forces.flatMap((force) => force.pieces).find((piece) => troopsByPieceId.get(piece.id)?.troops === 0);
  const emptiedUnit = units.find(({ unit }) => unit.id === emptyPiece?.unitInstanceId);
  const draggedPiece = forces.flatMap((force) => force.pieces).find((piece) => piece.id === dragged?.pieceId);
  const hasMixedForce = forces.some((force) => !canStandTogether(force.pieces));

  /** In a battle each Force takes one tile, which holds one Unit Type. */
  function canStandTogether(pieces: readonly SplitPiece[]): boolean {
    const unitTypes = new Set(pieces.map((piece) => units.find(({ unit }) => unit.id === piece.unitInstanceId)?.template.id));

    return isOnCampaignMap || unitTypes.size <= 1;
  }

  function change(next: Division) {
    setDivision(next);

    if (ground != null) {
      setChosenPlacements(resolvePlacements(placements, next.forces, ground));
    }

    // The refusal was about the division as it was sent.
    clearRefusal();
    // The button just pressed may be gone, and focus would fall out of the dialog with it.
    treesRef.current?.focus();
  }

  function reset() {
    change(initialDivision);
    // A Force cut out after this can be given the id of one cut out before it.
    setCollapseByForceId(new Map());
  }

  function endDrag() {
    setDragged(null);
    setDragOverForceId(null);
    setDraggedForceId(null);
  }

  function cut(pieceId: number, size: number) {
    if (ground == null || forces.length < MAXIMUM_SPLIT_FORCES) {
      change(cutOut(division, pieceId, size));
    }
  }

  function placeDraggedForce(location: SplitLocation) {
    if (draggedForceId != null) {
      setChosenPlacements(placeForce(placements, draggedForceId, location));
      clearRefusal();
    }
  }

  /** Escape, the backdrop and the close button all come through here, and closing mid-split would hide a refusal. */
  function closeUnlessSplitting() {
    if (!isLocked) {
      onClose();
    }
  }

  function submit() {
    if (ground != null) {
      const parts = forces.map((force) => {
        const location = placements.get(force.id);

        return {
          pieces: force.pieces.map(({ unitInstanceId, size }) => ({ battleUnitId: unitInstanceId, size })),
          direction: location == null || location === "Current" ? null : location,
        };
      });

      mapSplitMutation.mutate(parts, {
        onSuccess: () => {
          onSplitOnMap?.(unitIdsOf(forces[0]));
          onClose();
        },
      });
    } else if (isForBattle) {
      battleGroupsMutation.mutate(toBattleGroups(division));
    } else {
      splitMutation.mutate({ unitInstanceIds: units.map(({ unit }) => unit.id), groups: toSplitGroups(division) });
    }
  }

  function toHierarchyForces({ pieces }: ResultingForce): HierarchyForce[] {
    return pieces.flatMap((piece) => {
      const owner = units.find(({ unit }) => unit.id === piece.unitInstanceId);
      const divided = division.units.find((unit) => unit.unitInstanceId === piece.unitInstanceId);
      const pieceShare = troopsByPieceId.get(piece.id);

      if (owner == null || divided == null || pieceShare == null) {
        return [];
      }

      // An unled unit is sized by the troops it has left, which would hide its losses.
      const initialStrength = (piece.size * owner.unit.initialStrength) / divided.size;

      return [{ id: piece.id, template: owner.template, organisation: owner.organisation, troops: piece.size, current: { ...pieceShare, initialStrength } }];
    });
  }

  function renderTree(force: ResultingForce, label: string, leadership: GroupOfficers | undefined): ReactNode {
    const hierarchyForces = toHierarchyForces(force);
    // With nobody to lead them, some of the soldiers would be under no officer and left out.
    const root = buildCommandTree(hierarchyForces, leadership == null || leadership.isLeaderless ? [] : leadership.officers);
    const wholeIds = new Set(hierarchyForces.filter(({ organisation }) => organisation.kind === "unled").map(({ id }) => id));

    return (
      <FormationTree
        root={isForBattle || ground != null ? withWholeUnits(root, wholeIds) : root}
        label={`${label} formations`}
        collapse={collapseByForceId.get(force.id) ?? INITIAL_COLLAPSE_STATE}
        onCollapseChange={(collapse) => setCollapseByForceId((current) => new Map(current).set(force.id, collapse))}
        editing={
          isLocked
            ? undefined
            : {
                onCut: cut,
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
      title={dialogTitle("Split Force", forceName)}
      onClose={closeUnlessSplitting}
      width={DIALOG_WIDTH_PX}
      scrollBody={ground != null}
      panelClassName="thick-border-modal"
      footer={
        <div className="flex w-full gap-2">
          <Button variant="outline-secondary" className="mr-auto" onClick={reset} disabled={division === initialDivision || isLocked}>
            Reset
          </Button>
          <Button variant="outline-secondary" onClick={onClose} disabled={isLocked}>
            Cancel
          </Button>
          <Button variant="primary" onClick={submit} disabled={hasNothingToSend || hasMixedForce || isUnplaced || isAwaitingOfficers || emptyPiece != null || isLocked}>
            {isLocked ? "Splitting…" : forces.length > 1 ? `Split into ${forces.length} forces` : isForBattle && !hasNothingToSend ? "Keep together" : "Split"}
          </Button>
        </div>
      }>
      <div className="flex flex-col gap-3">
        <div className="flex flex-col gap-1 text-sm text-slate-600">
          <div>Click the line above a unit or formation to cut it out, drag one onto another force to move it there, or press a plus to join two forces.</div>
          <div>
            {ground != null
              ? "Force 1 stays on the current tile. Drag the label of every other force onto its destination tile. Splitting costs every unit 1 movement point, on top of the normal cost of reaching its tile, and lasts only for this battle."
              : isForBattle
                ? "This is free, lasts only for this battle, and can be changed until a force is deployed."
                : "Splitting the force will use all movement points for this turn."}
          </div>
        </div>

        <div
          ref={treesRef}
          tabIndex={-1}
          className="flex items-stretch overflow-auto outline-none"
          style={{ maxHeight: ground != null ? "max(14rem, min(640px, calc(100vh - 36rem)))" : "min(640px, calc(100vh - 18rem))" }}>
          {forces.map((force, index) => {
            const label = `Force ${index + 1}`;
            const previous = forces[index - 1];
            const canJoinPrevious = previous != null && canStandTogether([...previous.pieces, ...force.pieces]);
            const canAcceptDrop = draggedPiece != null && !force.pieces.includes(draggedPiece) && canStandTogether([...force.pieces, draggedPiece]);

            return (
              <Fragment key={force.id}>
                {previous != null ? (
                  <div className="flex w-6 shrink-0 items-center justify-center">
                    {canJoinPrevious ? (
                      <button
                        type="button"
                        className="flex h-5 w-5 cursor-pointer items-center justify-center rounded-sm text-slate-400 hover:bg-emerald-50 hover:text-emerald-600 focus:outline-none focus-visible:text-emerald-600"
                        aria-label={`Join force ${index} and force ${index + 1}`}
                        title="Join these two forces"
                        disabled={isLocked}
                        onClick={() => change(joinForces(division, previous.id, force.id))}>
                        <FaPlus aria-hidden className="text-xs" />
                      </button>
                    ) : null}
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
                  {ground != null ? (
                    <div className="mb-2 flex items-center justify-center gap-1.5">
                      <ForceHandle
                        label={label}
                        isFixed={index === 0}
                        isLocked={isLocked}
                        onDragStart={() => setDraggedForceId(force.id)}
                        onDragEnd={endDrag}
                      />
                      {placements.has(force.id) ? (
                        <FaCircleCheck role="img" aria-label="Destination selected" className="text-emerald-600" />
                      ) : (
                        <span className="text-xs text-amber-700">Please select destination</span>
                      )}
                    </div>
                  ) : null}
                  {forces.length > 1 && groupOfficers?.[index].isLeaderless ? (
                    <div className="mb-2 text-center text-xs text-amber-700">No officer can lead this force</div>
                  ) : null}
                  {renderTree(force, label, groupOfficers?.[index])}
                </div>
              </Fragment>
            );
          })}
        </div>

        {ground != null ? (
          <SplitLocationsPanel
            forces={forces}
            placements={placements}
            ground={ground}
            draggedForceId={draggedForceId}
            isLocked={isLocked}
            onDragStart={setDraggedForceId}
            onDragEnd={endDrag}
            onDrop={placeDraggedForce}
          />
        ) : null}

        {ground != null && forces.length >= MAXIMUM_SPLIT_FORCES ? (
          <Alert variant="warning">Nine is the most forces this can be split into, one for each tile.</Alert>
        ) : null}
        {hasMixedForce ? <Alert variant="warning">A tile can only hold one type of unit. Separate the types before splitting.</Alert> : null}
        {emptiedUnit != null ? <Alert variant="warning">Too few of {emptiedUnit.template.displayName}'s troops are left to divide it that way.</Alert> : null}
        {officersQuery.isError ? <Alert variant="danger">This force's officers could not be loaded.</Alert> : null}
        {refusal != null ? <Alert variant="danger">{refusal.message}</Alert> : null}
      </div>
    </Modal>
  );
}

/** The tree with each of these pieces as a single card, so nothing inside one can be cut. */
function withWholeUnits(node: HierarchyNode, wholeIds: ReadonlySet<number>): HierarchyNode {
  const isWhole = node.forceId != null && wholeIds.has(node.forceId);

  return { ...node, children: isWhole ? [] : node.children.map((child) => withWholeUnits(child, wholeIds)) };
}

/** What each Force asks of its officer, at full strength. An unled unit is divided by the troops it has left, but one that is not cut keeps its full strength. */
function toPiecesToLead(division: Division, units: readonly DivisibleUnit[]): PieceToLead[][] {
  const allPieces = division.forces.flatMap(({ pieces }) => pieces);

  return division.forces.map(({ pieces }) =>
    pieces.flatMap(({ id, unitInstanceId, size }) => {
      const owner = units.find(({ unit }) => unit.id === unitInstanceId);

      if (owner == null) {
        return [];
      }

      const { unit, organisation } = owner;
      const isCut = allPieces.filter((piece) => piece.unitInstanceId === unitInstanceId).length > 1;

      return [
        {
          id,
          unitInstanceId,
          unitTemplateId: unit.unitTemplateId,
          countedTroops: countTroops([{ organisation, troops: isCut ? size : unit.initialStrength }]),
          isCommissioned: organisation.kind === "commissioned",
        },
      ];
    }),
  );
}

function createInitialDivision(units: readonly DivisibleUnit[], isInBattle: boolean, battlePieces?: readonly BattlePiece[]): Division {
  return createDivision(
    units.map(({ unit, organisation }) => {
      const isUnled = organisation.kind === "unled";

      return {
        unitInstanceId: unit.id,
        joinsInAnyForce: isUnled || isInBattle,
        size: isUnled && !isInBattle ? unit.healthyTroops + unit.injuredTroops : unit.initialStrength,
        healthy: unit.healthyTroops,
        injured: unit.injuredTroops,
      };
    }),
    battlePieces,
  );
}

function dropTargetClass(canAcceptDrop: boolean, isDragOver: boolean): string {
  if (!canAcceptDrop) {
    return "border-slate-300";
  }

  return isDragOver ? "border-sky-500 ring-2 ring-sky-200" : "border-dashed border-sky-400";
}
