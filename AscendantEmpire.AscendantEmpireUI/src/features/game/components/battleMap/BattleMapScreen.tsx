import { useCallback, useMemo, useState } from "react";
import { FaArrowLeft } from "react-icons/fa6";
import { Alert, Button, Spinner, inputClass } from "@/components/ui";
import type { MoveDirection } from "@/features/game/api/forceMovementApi";
import type { BattleMapPosition, BattleMapUnit, UndeployedUnit } from "@/features/game/api/playerBattleMapApi";
import type { DivisibleUnit } from "@/features/game/components/splitForce/SplitFormationsDialog";
import SplitSelectedForceDialog from "@/features/game/components/splitForce/SplitSelectedForceDialog";
import { useDivisibleUnits } from "@/features/game/components/splitForce/useDivisibleUnits";
import { useBattleTurn } from "@/features/game/hooks/useBattleTurn";
import { useNumpadMovement } from "@/features/game/hooks/useNumpadMovement";
import { useBattleMapVisionQuery, useDeployForceMutation, usePlayerBattleMapQuery, useStepBattleForceMutation } from "@/features/game/hooks/usePlayerBattleMap";
import { nameOfPeople } from "@/features/game/unknownPeople";
import { directionBetween } from "@/features/map/util/mapDirections";
import { buildForceNode } from "@/features/settlements/components/forces/hierarchyTree";
import { useBattleMapBiomesQuery } from "@/hooks/useBattleMapBiomes";
import type { ToastVariant } from "@/hooks/useToast";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import { apiErrorMessages } from "@/util/apiErrors";
import BattleMapGrid, { type BattleMapGridUnit } from "./BattleMapGrid";
import BattleTurnControls from "./BattleTurnControls";
import { deploymentAreaTiles } from "./deploymentArea";
import ForceDeploymentPanel from "./ForceDeploymentPanel";
import { selectBattleMapView } from "./selectBattleMapView";
import { groupWaitingForces, type WaitingForce } from "./waitingForces";

/** One shared empty list, so the grid is not redrawn while the biomes load. */
const NO_BIOMES: BattleMapBiome[] = [];

/** Matches the server's limit. */
const MAXIMUM_SIGHT = 1_000;

/** Keeps the side panels clear of the sticky header as the board scrolls. */
const HEADER_CLEARANCE_PX = 64;

export interface BattleMapScreenProps {
  gameId: number | undefined;
  playerId: number | undefined;
  tile: BattleMapPosition;
  /** The Unit whose Battle button opened the map, or null when it was opened from the tile. */
  initialUnitId: number | null;
  /** Whether a click shows what a Unit would see from that tile, rather than selecting. */
  isCheckingVision: boolean;
  /** Whether something is open over the map, so the numpad should not move a Force behind it. */
  isCovered: boolean;
  openToast: (message: string, variant?: ToastVariant) => void;
  /** Where the game's fixed toolbar ends, so the header can stay in view below it. */
  toolbarBottomPx: number;
  /** The player's own ruler, title first. Undefined until it is known. */
  ruler: string | undefined;
  factionNameByPlayerId: ReadonlyMap<number, string>;
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;
  onClose: () => void;
}

/** A battle map shown in place of the campaign map, under the fog of whichever Force is selected. */
export default function BattleMapScreen({
  gameId,
  playerId,
  tile,
  initialUnitId,
  isCheckingVision,
  isCovered,
  openToast,
  toolbarBottomPx,
  ruler,
  factionNameByPlayerId,
  unitImageSrcByUnitTemplateId,
  unitNameByUnitTemplateId,
  onClose,
}: BattleMapScreenProps) {
  /** The map id of the Unit last clicked, null for empty ground, or undefined until the player clicks something. */
  const [clickedUnitId, setClickedUnitId] = useState<number | null>();
  const [showNumbers, setShowNumbers] = useState(false);
  const [showLegend, setShowLegend] = useState(false);
  const [sight, setSight] = useState("1");
  const [visionTile, setVisionTile] = useState<BattleMapPosition | null>(null);
  const [splittingForceKey, setSplittingForceKey] = useState<string | null>(null);
  /** Everything in the deployment panel entry being dragged. */
  const [draggedUnits, setDraggedUnits] = useState<readonly UndeployedUnit[] | null>(null);

  if (!isCheckingVision && visionTile != null) {
    setVisionTile(null);
  }

  const sightValue = sight.trim() === "" ? NaN : Number(sight);
  const isSightValid = sightValue >= 0 && sightValue <= MAXIMUM_SIGHT;
  const isVisionShown = isCheckingVision && visionTile != null && isSightValid;

  const { data: biomes, error: biomeError } = useBattleMapBiomesQuery();
  const mapQuery = usePlayerBattleMapQuery(gameId, playerId, tile.x, tile.y);
  const visionQuery = useBattleMapVisionQuery(isVisionShown ? { ...tile, battleX: visionTile.x, battleY: visionTile.y, sight: sightValue } : null);

  const { mutate: deploy, isPending: isDeploying, error: deploymentError } = useDeployForceMutation();

  const map = mapQuery.data;
  const battleId = map?.battleId ?? null;
  const battleTurn = useBattleTurn(gameId, playerId, battleId);
  const vision = isVisionShown ? visionQuery.data : undefined;

  const initialMapUnitId = map?.units.find((unit) => unit.unitInstanceId === initialUnitId)?.id ?? null;
  const selectedUnitId = clickedUnitId === undefined ? initialMapUnitId : clickedUnitId;

  const selection = useMemo(() => (map ? selectBattleMapView(map, selectedUnitId) : null), [map, selectedUnitId]);
  const visionTileKeys = useMemo(
    () => (vision ? new Set(vision.tiles.filter((seen) => seen.isWatched).map((seen) => `${seen.x},${seen.y}`)) : null),
    [vision],
  );

  const ownUnits = map?.units;
  const enemies = selection?.enemies;

  const units = useMemo(() => {
    const describe = (unit: BattleMapUnit) => `${unitNameByUnitTemplateId?.get(unit.unitTemplateId) ?? "Unit"}, ${unit.healthyTroops + unit.injuredTroops} troops`;

    return [
      ...(ownUnits ?? []).map<BattleMapGridUnit>((unit) => ({ ...unit, label: describe(unit) })),
      // A vision check is not any Force's view, so nobody's enemies belong on it.
      ...(vision ? [] : (enemies ?? [])).map<BattleMapGridUnit>((unit) => ({
        ...unit,
        label: `${nameOfPeople(unit.ownerPlayerId, factionNameByPlayerId)}: ${describe(unit)}`,
      })),
    ];
  }, [ownUnits, enemies, vision, factionNameByPlayerId, unitNameByUnitTemplateId]);

  const handleTileClick = useCallback(
    (x: number, y: number) => {
      if (isCheckingVision) {
        setVisionTile({ x, y });
      } else {
        setClickedUnitId(null);
      }
    },
    [isCheckingVision],
  );

  const handleUnitClick = useCallback(
    (unitId: number) => {
      if (isCheckingVision) {
        const clicked = units.find((unit) => unit.id === unitId);

        if (clicked) {
          setVisionTile({ x: clicked.x, y: clicked.y });
        }
      } else if (ownUnits?.some((unit) => unit.id === unitId)) {
        setClickedUnitId(unitId);
      }
    },
    [isCheckingVision, units, ownUnits],
  );

  const { mutate: step, isPending: isStepping } = useStepBattleForceMutation((error) => openToast(apiErrorMessages(error).join(" "), "danger"));
  const selectedUnit = ownUnits?.find((unit) => unit.id === selectedUnitId);

  const stepSelected = (direction: MoveDirection) => {
    // One step at a time, so that each starts from where the last one ended.
    if (selectedUnit && !isStepping) {
      step({ battleUnitId: selectedUnit.id, direction });
    }
  };

  useNumpadMovement({
    enabled: !isCheckingVision && !isCovered && splittingForceKey == null,
    isMapHidden: false,
    selectedForceCount: selectedUnit ? 1 : 0,
    onStep: stepSelected,
    // Only one Force can be selected on a battle map.
    onUnsupportedSelection: () => {},
  });

  // The grid is memoised, so this keeps one identity while nothing it reads has changed.
  const handleTileHold = useCallback(
    (x: number, y: number) => {
      if (isCheckingVision || !selectedUnit || isStepping) {
        return;
      }

      const direction = directionBetween(selectedUnit, { x, y });

      if (direction) {
        step({ battleUnitId: selectedUnit.id, direction });
      } else {
        openToast("Forces can only be moved to a neighbouring tile for now.", "warning");
      }
    },
    [isCheckingVision, selectedUnit, isStepping, step, openToast],
  );

  const mapSize = map?.size;
  const draggedArea = draggedUnits?.[0].deploymentArea;
  const deploymentArea = useMemo(() => (draggedArea && mapSize ? deploymentAreaTiles(draggedArea, mapSize) : null), [draggedArea, mapSize]);

  const handleDeploymentDrop = useCallback(
    (x: number, y: number) => {
      if (draggedUnits == null) {
        return;
      }

      const battleUnitIds = draggedUnits.map((unit) => unit.id);

      setDraggedUnits(null);
      // Selected so that what it sees shows at once.
      deploy({ battleUnitIds, x, y }, { onSuccess: () => setClickedUnitId(battleUnitIds[0]) });
    },
    [draggedUnits, deploy],
  );

  const waitingForces = useMemo(() => groupWaitingForces(map?.undeployedUnits ?? []), [map]);
  const waitingUnits = useMemo(() => waitingForces.flatMap((force) => force.units), [waitingForces]);
  const { divisibleUnits } = useDivisibleUnits(gameId, playerId, waitingUnits);
  const splittingForce = waitingForces.find((force) => force.key === splittingForceKey);

  const deploymentPanelProps = {
    ruler,
    units: map?.undeployedUnits ?? [],
    unitImageSrcByUnitTemplateId,
    unitNameByUnitTemplateId,
    splittableForceKeys: new Set(waitingForces.filter((force) => canSplit(force, divisibleUnits)).map((force) => force.key)),
    onSplitForce: setSplittingForceKey,
    canDrag: !isDeploying,
    onDragStart: setDraggedUnits,
    onDragEnd: () => setDraggedUnits(null),
  };

  const sidePanelTopPx = toolbarBottomPx + HEADER_CLEARANCE_PX;
  const sidePanelProps = {
    className: "sticky w-40 shrink-0 overflow-y-auto",
    style: { top: sidePanelTopPx, maxHeight: `calc(100vh - ${sidePanelTopPx}px)` },
  };

  const failedQuery = [mapQuery, battleTurn, ...(isVisionShown ? [visionQuery] : [])].find((query) => query.error != null);
  const problems = [failedQuery?.error, biomeError, deploymentError].flatMap((error) => (error ? apiErrorMessages(error) : []));

  return (
    <section aria-label={`Battle map (${tile.x}, ${tile.y})`}>
      <header
        className="z-10 flex flex-wrap items-center gap-3 border-b border-slate-200 bg-stone-100 px-3 py-2"
        style={{ position: "sticky", top: toolbarBottomPx }}>
        <Button variant="outline-secondary" onClick={onClose}>
          <FaArrowLeft aria-hidden /> Campaign Map
        </Button>
        <h2 className="m-0 text-base font-semibold">
          Battle map ({tile.x}, {tile.y})
        </h2>
        <Button variant={showNumbers ? "primary" : "outline-primary"} aria-pressed={showNumbers} onClick={() => setShowNumbers((shown) => !shown)}>
          Heights
        </Button>
        <Button variant={showLegend ? "primary" : "outline-primary"} aria-pressed={showLegend} onClick={() => setShowLegend((shown) => !shown)}>
          Legend
        </Button>
        {isCheckingVision && (
          <label className="flex items-center gap-2 text-sm">
            Sight
            <span className="w-24">
              <input
                type="number"
                min={0}
                max={MAXIMUM_SIGHT}
                step="any"
                className={inputClass}
                value={sight}
                onChange={(event) => setSight(event.target.value)}
              />
            </span>
          </label>
        )}
        {(mapQuery.isFetching || visionQuery.isFetching) && <Spinner size="sm" />}
        {battleId != null && battleTurn.turn && (
          <BattleTurnControls
            gameId={gameId}
            playerId={playerId}
            battleId={battleId}
            turn={battleTurn.turn}
            hasForcesToDeploy={waitingForces.length > 0}
            isOrderPending={isStepping || isDeploying}
            openToast={openToast}
          />
        )}
      </header>

      {problems.length > 0 && (
        <div role="alert" className="mt-3">
          <Alert variant="danger" className="flex items-center justify-between gap-3">
            <span>{problems.join(" ")}</span>
            {failedQuery && (
              <Button variant="outline-secondary" onClick={() => void failedQuery.refetch()}>
                Try again
              </Button>
            )}
          </Alert>
        </div>
      )}

      {map && selection && (
        <div className="mt-3 flex flex-col gap-3">
          <ForceDeploymentPanel area="North" {...deploymentPanelProps} />
          <ForceDeploymentPanel area="Centre" {...deploymentPanelProps} />
          <div className="flex items-start gap-3">
            <ForceDeploymentPanel area="West" {...deploymentPanelProps} {...sidePanelProps} />
            <div className="min-w-0 grow">
              <BattleMapGrid
                size={vision?.size ?? map.size}
                tiles={vision?.tiles ?? map.tiles}
                biomes={biomes ?? NO_BIOMES}
                showNumbers={showNumbers}
                showLegend={showLegend}
                watchedTileKeys={visionTileKeys ?? selection.watchedTileKeys}
                units={units}
                selectedUnitIds={selection.selectedUnitIds}
                initialUnitId={initialMapUnitId}
                unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
                onTileClick={handleTileClick}
                onTileHold={handleTileHold}
                onUnitClick={handleUnitClick}
                deploymentArea={deploymentArea}
                onDeploymentDrop={handleDeploymentDrop}
              />
            </div>
            <ForceDeploymentPanel area="East" {...deploymentPanelProps} {...sidePanelProps} />
          </div>
          <ForceDeploymentPanel area="South" {...deploymentPanelProps} />
        </div>
      )}

      <SplitSelectedForceDialog
        units={splittingForce?.units ?? null}
        battlePieces={splittingForce?.pieces}
        gameId={gameId}
        playerId={playerId}
        onClose={() => setSplittingForceKey(null)}
      />
    </section>
  );
}

/** Whether a Force has several pieces to regroup, or a commissioned Unit with formations to cut. */
function canSplit({ units, pieces }: WaitingForce, divisibleUnits: readonly DivisibleUnit[]): boolean {
  return (
    pieces.length > 1 ||
    divisibleUnits.some(
      ({ unit, template, organisation }) =>
        units.includes(unit) &&
        organisation.kind === "commissioned" &&
        buildForceNode({ id: unit.id, template, organisation, troops: unit.initialStrength }).children.length > 1,
    )
  );
}
