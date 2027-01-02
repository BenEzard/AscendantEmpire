import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { FaArrowLeft, FaListUl, FaPersonMilitaryRifle, FaRightToBracket } from "react-icons/fa6";
import { Alert, Button, Spinner, ToggleSwitch, inputClass } from "@/components/ui";
import type { MoveDirection } from "@/features/game/api/forceMovementApi";
import type {
  BattleActionType,
  BattleDeploymentArea,
  BattleMapPosition,
  BattleMapUnit,
  OwnBattleMapUnit,
  UndeployedUnit,
} from "@/features/game/api/playerBattleMapApi";
import ContextActionToolbar from "@/features/game/components/ContextActionToolbar";
import type { DivisibleUnit } from "@/features/game/components/splitForce/SplitFormationsDialog";
import SplitSelectedForceDialog from "@/features/game/components/splitForce/SplitSelectedForceDialog";
import { useDivisibleUnits } from "@/features/game/components/splitForce/useDivisibleUnits";
import { useBattleTurn } from "@/features/game/hooks/useBattleTurn";
import { campaignPossibleActionsKey } from "@/features/game/hooks/useCampaignPossibleActions";
import { useNumpadMovement } from "@/features/game/hooks/useNumpadMovement";
import { useBattleMapVisionQuery, useDeployForceMutation, usePlayerBattleMapQuery, useStepBattleForceMutation } from "@/features/game/hooks/usePlayerBattleMap";
import { nameOfPeople } from "@/features/game/unknownPeople";
import { directionBetween } from "@/features/map/util/mapDirections";
import type { NotificationGroup, NotificationItem } from "@/features/notifications/types";
import { useNotificationsTab } from "@/features/notifications/useNotificationsTab";
import { buildForceNode } from "@/features/settlements/components/forces/hierarchyTree";
import SidePanel, { type SidePanelTab } from "@/features/sidepanel/SidePanel";
import { useBattleMapBiomesQuery } from "@/hooks/useBattleMapBiomes";
import type { ToastVariant } from "@/hooks/useToast";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import { apiErrorMessages } from "@/util/apiErrors";
import { getBattleActionIcon } from "./battleActionRegistry";
import { nameOfGroup } from "./battleForces";
import BattleForcesPanel from "./BattleForcesPanel";
import BattleForceToolbar from "./BattleForceToolbar";
import BattleMapGrid, { type BattleMapGridUnit } from "./BattleMapGrid";
import BattleMapLegend from "./BattleMapLegend";
import BattleTileToolbar from "./BattleTileToolbar";
import { buildBattleNotificationGroups } from "./battleNotifications";
import BattleTurnControls from "./BattleTurnControls";
import { deploymentAreaTiles, type TileBlock } from "./deploymentArea";
import ForceDeploymentPanel from "./ForceDeploymentPanel";
import { selectBattleMapView } from "./selectBattleMapView";
import { groupWaitingForces, type WaitingForce } from "./waitingForces";

/** One shared empty list, so the grid is not redrawn while the biomes load. */
const NO_BIOMES: BattleMapBiome[] = [];
const NO_NOTIFICATIONS: NotificationGroup[] = [];

const DEPLOYMENT_TAB_KEY = "deployment";

/** Matches the server's limit. */
const MAXIMUM_SIGHT = 1_000;

/** Remove in F-18. What the toolbar's hot-seat buttons need to know about the battle being shown. */
export interface ShownBattleTurn {
  battleId: number;
  isYourTurn: boolean;
  /** Whether a step or deployment is still being carried out. */
  isOrderPending: boolean;
}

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
  onSidePanelOpenChange?: (open: boolean) => void;
  /** Remove in F-18. Told the battle turn as it changes, and null when there is none or the map closes. Must keep one identity. */
  onBattleTurnChange?: (turn: ShownBattleTurn | null) => void;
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
  onSidePanelOpenChange,
  onBattleTurnChange,
}: BattleMapScreenProps) {
  const sectionRef = useRef<HTMLElement>(null);
  const queryClient = useQueryClient();
  /** The map id of the Unit last clicked, null for empty ground, or undefined until the player clicks something. */
  const [clickedUnitId, setClickedUnitId] = useState<number | null>();
  /** The clicked tile beside the selected Force, with the Force and place it was clicked for. */
  const [inspectedTile, setInspectedTile] = useState<(BattleMapPosition & { forceKey: string }) | null>(null);
  const [showNumbers, setShowNumbers] = useState(false);
  const [sight, setSight] = useState("1");
  const [visionTile, setVisionTile] = useState<BattleMapPosition | null>(null);
  const [splittingForceKey, setSplittingForceKey] = useState<string | null>(null);
  /** The group on the map being split, kept as it was when the dialog opened so that fetching the map again does not change it. */
  const [splittingUnits, setSplittingUnits] = useState<readonly OwnBattleMapUnit[] | null>(null);
  /** Everything in the deployment panel entry being dragged. */
  const [draggedUnits, setDraggedUnits] = useState<readonly UndeployedUnit[] | null>(null);
  /** The deployment area last asked for, as a new object each time so that asking again scrolls again. */
  const [scrollTarget, setScrollTarget] = useState<TileBlock | null>(null);
  /** The area of the deployment entry last clicked, marked on the map until the map is clicked or a Force is deployed there. */
  const [markedArea, setMarkedArea] = useState<BattleDeploymentArea | null>(null);
  /** The deployment section last asked for by a notification, as a new object each time. */
  const [deploymentRequest, setDeploymentRequest] = useState<{ key: string; area: BattleDeploymentArea } | null>(null);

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

  const selectedUnit = ownUnits?.find((unit) => unit.id === selectedUnitId);
  const selectedForceKey = selectedUnit ? `${selectedUnit.id}:${selectedUnit.x},${selectedUnit.y}` : null;

  // Adjusted during render, so a tile is never described for a Force that has moved or is no longer selected.
  if (inspectedTile != null && inspectedTile.forceKey !== selectedForceKey) {
    setInspectedTile(null);
  }

  if (splittingUnits != null && !selectedUnit) {
    setSplittingUnits(null);
  }

  const selectedGroup = useMemo(() => map?.groupSteps.find((group) => selectedUnitId != null && group.battleUnitIds.includes(selectedUnitId)), [map, selectedUnitId]);
  const steps = selectedGroup?.steps;
  const blockedTiles = useMemo(() => (isCheckingVision ? undefined : steps?.filter((step) => step.isClosedByTerrain)), [isCheckingVision, steps]);

  /** Describes a tile beside the selected Force. Returns false for any other tile. */
  const inspectTile = useCallback(
    (x: number, y: number) => {
      if (!selectedUnit || selectedForceKey == null || !directionBetween(selectedUnit, { x, y })) {
        return false;
      }

      setInspectedTile({ x, y, forceKey: selectedForceKey });

      return true;
    },
    [selectedUnit, selectedForceKey],
  );

  const handleTileClick = useCallback(
    (x: number, y: number) => {
      setMarkedArea(null);

      if (isCheckingVision) {
        setVisionTile({ x, y });
      } else if (!inspectTile(x, y)) {
        setClickedUnitId(null);
      }
    },
    [isCheckingVision, inspectTile],
  );

  const handleUnitClick = useCallback(
    (unitId: number) => {
      setMarkedArea(null);

      const clicked = units.find((unit) => unit.id === unitId);

      if (isCheckingVision) {
        if (clicked) {
          setVisionTile({ x: clicked.x, y: clicked.y });
        }
      } else if (ownUnits?.some((unit) => unit.id === unitId)) {
        setClickedUnitId(unitId);
        setInspectedTile(null);
      } else if (clicked) {
        inspectTile(clicked.x, clicked.y);
      }
    },
    [isCheckingVision, units, ownUnits, inspectTile],
  );

  const { mutate: step, isPending: isStepping } = useStepBattleForceMutation((error) => openToast(apiErrorMessages(error).join(" "), "danger"));

  const isYourTurn = battleTurn.turn?.isYourTurn;
  const isOrderPending = isStepping || isDeploying;

  // Remove in F-18.
  useEffect(() => {
    onBattleTurnChange?.(battleId != null && isYourTurn != null ? { battleId, isYourTurn, isOrderPending } : null);

    return () => onBattleTurnChange?.(null);
  }, [onBattleTurnChange, battleId, isYourTurn, isOrderPending]);

  // The campaign's notifications count the Units that can still move in each battle, which this map may have changed.
  useEffect(
    () => () => {
      void queryClient.invalidateQueries({ queryKey: campaignPossibleActionsKey(gameId, playerId) });
    },
    [queryClient, gameId, playerId],
  );

  const notificationGroups = useMemo(
    () => (map && isYourTurn ? buildBattleNotificationGroups(map, unitImageSrcByUnitTemplateId, unitNameByUnitTemplateId) : NO_NOTIFICATIONS),
    [map, isYourTurn, unitImageSrcByUnitTemplateId, unitNameByUnitTemplateId],
  );

  const scrollToUnit = useCallback((unitId: number) => {
    // Optional-called because jsdom doesn't implement scrollIntoView.
    sectionRef.current?.querySelector(`[data-battle-unit-ids~="${unitId}"]`)?.scrollIntoView?.({ block: "center", inline: "center", behavior: "smooth" });
  }, []);

  const handleNotificationClick = useCallback(
    ({ action }: NotificationItem) => {
      if (action?.kind === "select-battle-unit") {
        setClickedUnitId(action.battleUnitId);
        setInspectedTile(null);
        scrollToUnit(action.battleUnitId);
      } else if (action?.kind === "show-deployment") {
        setDeploymentRequest({ key: DEPLOYMENT_TAB_KEY, area: action.area });
      }
    },
    [scrollToUnit],
  );

  // In an effect because the section is not there until its tab is showing.
  useEffect(() => {
    if (deploymentRequest) {
      sectionRef.current?.querySelector(`[data-deployment-area="${deploymentRequest.area}"]`)?.scrollIntoView?.({ block: "nearest", behavior: "smooth" });
    }
  }, [deploymentRequest]);

  const notificationsTab = useNotificationsTab(notificationGroups, handleNotificationClick);

  const stepSelected = (direction: MoveDirection) => {
    // One step at a time, so that each starts from where the last one ended.
    if (selectedUnit && !isStepping) {
      step({ battleUnitId: selectedUnit.id, direction });
    }
  };

  useNumpadMovement({
    enabled: !isCheckingVision && !isCovered && splittingForceKey == null && splittingUnits == null,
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
  const shownArea = draggedUnits?.[0].deploymentArea ?? markedArea;
  const deploymentArea = useMemo(() => (shownArea && mapSize ? deploymentAreaTiles(shownArea, mapSize) : null), [shownArea, mapSize]);

  const handleDeploymentDrop = useCallback(
    (x: number, y: number) => {
      if (draggedUnits == null) {
        return;
      }

      const battleUnitIds = draggedUnits.map((unit) => unit.id);
      const [{ deploymentArea: area }] = draggedUnits;

      setDraggedUnits(null);
      deploy(
        { battleUnitIds, x, y },
        {
          onSuccess: () => {
            // Selected so that what it sees shows at once.
            setClickedUnitId(battleUnitIds[0]);
            setMarkedArea((marked) => (marked === area ? null : marked));
          },
        },
      );
    },
    [draggedUnits, deploy],
  );

  const ownPieces = useMemo(() => (map ? [...map.units, ...map.undeployedUnits] : []), [map]);
  const waitingForces = useMemo(() =>groupWaitingForces(map?.undeployedUnits ?? []), [map]);
  const waitingUnits = useMemo(() => waitingForces.flatMap((force) => force.units), [waitingForces]);
  const { divisibleUnits } = useDivisibleUnits(gameId, playerId, waitingUnits);
  const splittingForce = waitingForces.find((force) => force.key === splittingForceKey);

  const deploymentTab: SidePanelTab = {
    key: DEPLOYMENT_TAB_KEY,
    label: "Deployment",
    icon: <FaRightToBracket />,
    isAvailable: waitingForces.length > 0,
    opensPanel: true,
    content: (
      <ForceDeploymentPanel
        ruler={ruler}
        units={map?.undeployedUnits ?? []}
        ownPieces={ownPieces}
        unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
        unitNameByUnitTemplateId={unitNameByUnitTemplateId}
        splittableForceKeys={new Set(waitingForces.filter((force) => canSplit(force, divisibleUnits)).map((force) => force.key))}
        onSplitForce={setSplittingForceKey}
        canDrag={!isDeploying}
        onDragStart={setDraggedUnits}
        onDragEnd={() => setDraggedUnits(null)}
        onShowArea={(area) => {
          if (mapSize) {
            setMarkedArea(area);
            setScrollTarget(deploymentAreaTiles(area, mapSize));
          }
        }}
      />
    ),
  };

  const forcesTab: SidePanelTab = {
    key: "forces",
    label: "Forces",
    icon: <FaPersonMilitaryRifle />,
    isAvailable: true,
    content: map && selection && (
      <BattleForcesPanel
        units={map.units}
        ownPieces={ownPieces}
        selectedUnitIds={selection.selectedUnitIds}
        unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
        unitNameByUnitTemplateId={unitNameByUnitTemplateId}
        onShowUnit={scrollToUnit}
      />
    ),
  };

  const legendTab: SidePanelTab = {
    key: "legend",
    label: "Legend",
    icon: <FaListUl />,
    isAvailable: true,
    content: map && (
      <>
        {biomes && <BattleMapLegend tiles={vision?.tiles ?? map.tiles} biomes={biomes} />}
        <div className="p-2">
          <ToggleSwitch id={0} value={showNumbers} onChange={(_id, value) => setShowNumbers(value)} label="Show heights" />
        </div>
      </>
    ),
  };

  const selectedUnits = ownUnits?.filter((unit) => selection?.selectedUnitIds.has(unit.id)) ?? [];

  const takeAction = (actionType: BattleActionType) => {
    if (actionType === "SplitForce") {
      setSplittingUnits(selectedUnits);
    }
  };

  // Not while a step is under way, because the Force is about to be somewhere else.
  const contextActions = (isCheckingVision ? [] : (selectedGroup?.actions ?? [])).map((action) => ({
    ...action,
    key: action.actionType,
    icon: getBattleActionIcon(action.actionType),
    isEnabled: action.isEnabled && !isStepping,
    onClick: () => takeAction(action.actionType),
  }));

  // The Force's own tile, until one beside it is clicked.
  const shownPosition = isCheckingVision ? null : (inspectedTile ?? selectedUnit);
  const shownTile = map?.tiles.find((candidate) => candidate.x === shownPosition?.x && candidate.y === shownPosition.y) ?? null;
  const shownGroundName = biomes?.find((biome) => biome.battleMapBiomeType === shownTile?.battleMapBiomeTypeId)?.name;

  const failedQuery = [mapQuery, battleTurn, ...(isVisionShown ? [visionQuery] : [])].find((query) => query.error != null);
  const problems = [failedQuery?.error, biomeError, deploymentError].flatMap((error) => (error ? apiErrorMessages(error) : []));

  return (
    <section ref={sectionRef} aria-label={`Battle map (${tile.x}, ${tile.y})`}>
      <SidePanel
        toolbarBottomPx={toolbarBottomPx}
        tabs={[notificationsTab, deploymentTab, forcesTab, legendTab]}
        openRequest={deploymentRequest}
        onOpenChange={onSidePanelOpenChange}
      />

      {/* The right padding keeps End Battle Turn clear of the side panel's button. */}
      <header
        className="z-10 flex flex-wrap items-center gap-3 border-b border-slate-200 bg-stone-100 py-2 pl-3 pr-16"
        style={{ position: "sticky", top: toolbarBottomPx }}>
        <Button variant="outline-secondary" onClick={onClose}>
          <FaArrowLeft aria-hidden /> Campaign Map
        </Button>
        <h2 className="m-0 text-base font-semibold">
          Battle map ({tile.x}, {tile.y})
        </h2>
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
            isOrderPending={isOrderPending}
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
        <div className="mt-3">
          <BattleMapGrid
            size={vision?.size ?? map.size}
            tiles={vision?.tiles ?? map.tiles}
            biomes={biomes ?? NO_BIOMES}
            showNumbers={showNumbers}
            watchedTileKeys={visionTileKeys ?? selection.watchedTileKeys}
            units={units}
            selectedUnitIds={selection.selectedUnitIds}
            blockedTiles={blockedTiles}
            initialUnitId={initialMapUnitId}
            unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
            onTileClick={handleTileClick}
            onTileHold={handleTileHold}
            onUnitClick={handleUnitClick}
            deploymentArea={deploymentArea}
            onDeploymentDrop={draggedUnits ? handleDeploymentDrop : undefined}
            scrollTarget={scrollTarget}
          />
        </div>
      )}

      {selection && selectedUnit && (
        <div className="command-dock">
          <ContextActionToolbar visible={contextActions.length > 0} actions={contextActions} />
          <div className="command-dock__row">
            <BattleTileToolbar tile={shownTile} groundName={shownGroundName} step={steps?.find((step) => step.x === shownTile?.x && step.y === shownTile.y)} />
            <BattleForceToolbar
              units={selectedUnits}
              ownPieces={ownPieces}
              unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
              unitNameByUnitTemplateId={unitNameByUnitTemplateId}
              onShowUnit={scrollToUnit}
            />
          </div>
        </div>
      )}

      <SplitSelectedForceDialog
        units={splittingForce?.units ?? null}
        forceName={splittingForce?.forceName}
        battlePieces={splittingForce?.pieces}
        gameId={gameId}
        playerId={playerId}
        onClose={() => setSplittingForceKey(null)}
      />

      {map && selectedUnit && splittingUnits && (
        <SplitSelectedForceDialog
          units={splittingUnits}
          forceName={nameOfGroup(splittingUnits, ownPieces, unitNameByUnitTemplateId)}
          ground={{ origin: selectedUnit, steps: steps ?? [], tiles: map.tiles, biomes: biomes ?? NO_BIOMES }}
          gameId={gameId}
          playerId={playerId}
          onClose={() => setSplittingUnits(null)}
          onSplitOnMap={([stayingUnitId]) => {
            setClickedUnitId(stayingUnitId);
            setInspectedTile(null);
          }}
        />
      )}
    </section>
  );
}

/** Whether a Force has pieces of one Unit Type to regroup, several types to separate, or a commissioned Unit with formations to cut. */
function canSplit({ units, pieces }: WaitingForce, divisibleUnits: readonly DivisibleUnit[]): boolean {
  const unitTypeCount = new Set(units.map((unit) => unit.unitTemplateId)).size;
  const groupCount = new Set(pieces.map((piece) => piece.battleGroupNumber)).size;

  return (
    pieces.length > unitTypeCount ||
    groupCount < unitTypeCount ||
    divisibleUnits.some(
      ({ unit, template, organisation }) =>
        units.includes(unit) &&
        organisation.kind === "commissioned" &&
        buildForceNode({ id: unit.id, template, organisation, troops: unit.initialStrength }).children.length > 1,
    )
  );
}
