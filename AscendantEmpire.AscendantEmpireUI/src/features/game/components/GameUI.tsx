import ToolBar from "@/components/ui/toolbar/Toolbar";
import CurrentTurnRulerIndicator from "@/features/game/components/CurrentTurnRulerIndicator";
import AssetManagerDialog from "@/features/game/assets/manager/AssetManagerDialog";
import { usePlayerCampaignMapTilesQuery } from "@/features/map/hooks/useCampaignMapTiles";
import TileGrid, { TILE_SIZE_PX } from "@/features/map/components/TileGrid";
import type { ObservedStructureTile, TileAssetMarker, TileCell } from "@/features/map/components/TileTypes";
import type { SettlementTier } from "@/types/map/SettlementTier";
import { buildTiles2d, type TileCellSourceMap } from "@/features/map/util/buildTiles2d";
import { useCampaignMapBiomesQuery } from "@/hooks/useCampaignMapBiomes";
import { useCampaignMapGeographiesQuery } from "@/hooks/useCampaignMapGeographies";
import { useUnitDisplayInfoQuery } from "@/features/map/hooks/useUnitDisplayInfo";
import { useCallback, useMemo, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { useQueryClient } from "@tanstack/react-query";
import { Alert, ConfirmDialog, Spinner } from "@/components/ui";
import UnitDesigner from "@/features/unitdesign/UnitDesigner";
import DomesticAdvisorDialog from "@/features/game/advisors/domestic/DomesticAdvisorDialog";
import ForeignAdvisorDialog from "@/features/game/advisors/foreign/ForeignAdvisorDialog";
import type { GamePlayer } from "@/features/game/api/gamePlayersApi";
import MilitaryAdvisorDialog from "@/features/game/advisors/military/MilitaryAdvisorDialog";
import ScienceAdvisorDialog from "@/features/game/advisors/science/ScienceAdvisorDialog";
import BattleMapScreen, { type ShownBattleTurn } from "./battleMap/BattleMapScreen";
import CreateSettlementDialog from "./CreateSettlementDialog";
import ReplaceStructureDialog from "./ReplaceStructureDialog";
import SettlementManagerDialog from "./SettlementManagerDialog";
import { ownedSettlementOnTile } from "./ownedSettlementOnTile";
import { tileDoubleClickTarget } from "./tileDoubleClickTarget";
import SplitSelectedForceDialog from "./splitForce/SplitSelectedForceDialog";
import ManageResourcesDialog from "./ManageResourcesDialog";
import SelectedForceMovementModePicker from "./movementMode/SelectedForceMovementModePicker";
import { readMovementModes } from "../hooks/useMovementMode";
import { describeFounding } from "@/features/game/hooks/useSettleForce";
import { useManageResourcesDialogData } from "@/features/game/hooks/useManageResourcesDialogData";
import { describeTake, useTakeResourcesMutation } from "@/features/game/hooks/useTakeResources";
import OpenGameDialog from "./OpenGameDialog";
import VisionSettingsOffcanvas from "./VisionSettingsOffcanvas";
import { enterGame } from "@/features/auth/api/authApi";
import ContextActionToolbar from "./ContextActionToolbar";
import ForceSelectionToolbar from "./ForceSelectionToolbar";
import SettlementSelectionToolbar from "./SettlementSelectionToolbar";
import TileToolbar, { type TileToolbarTile } from "./TileToolbar";
import NotificationsHost from "@/features/notifications/NotificationsHost";
import { NotificationsProvider } from "@/features/notifications/useNotifications";
import type { PlayerNotification } from "@/features/notifications/api/notificationsApi";
import { usePlayerNotificationsQuery } from "@/features/notifications/hooks/useNotificationsQuery";
import { useToast } from "@/hooks/useToast";
import { useElementBottomPx } from "@/hooks/useElementBottomPx";
import { useGameSession } from "../hooks/useGameSession";
import { useVisionTool } from "../hooks/useVisionTool";
import { useFogOfWar } from "../hooks/useFogOfWar";
import { useForceSelection } from "../hooks/useForceSelection";
import { useForceStepMutation } from "../hooks/useForceStep";
import { useEndTurnMutation } from "../hooks/useEndTurn";
// Remove in F-18. Temporary developer hot-seat switching.
import { useDevEndTurnSwitch } from "../hooks/useDevEndTurnSwitch";
import { useNumpadMovement } from "../hooks/useNumpadMovement";
import type { MoveDirection } from "../api/forceMovementApi";
import type { PossibleAction } from "../api/turnApi";
import { useTileRendering } from "../hooks/useTileRendering";
import { useAssetPanels } from "../hooks/useAssetPanels";
import { useBattleMapView, type OpenBattleMap } from "../hooks/useBattleMapView";
import { usePlayerBattleMapTilesQuery } from "../hooks/usePlayerBattleMap";
import { useGameToolbar } from "./useGameToolbar";
import AssetPanel from "./AssetPanel";
import { describeRiverStep } from "./describeRiverStep";
import { useKnownForcesQuery, useKnownStructuresQuery, useSightingReportsQuery } from "@/features/intelligence/hooks/useIntelligenceQueries";
import { usePlayerMapResourcesQuery } from "@/features/map/hooks/usePlayerMapResources";
import { usePlayerTileAssetsQuery } from "@/features/map/hooks/usePlayerTileAssets";
import { groupMapResourcesByTile } from "@/features/map/util/mapResourceMarkers";
import { groupKnownForcesByUnobservedTile } from "@/features/intelligence/knownForceMarkers";
import { groupKnownStructuresByUnobservedTile } from "@/features/intelligence/knownStructureMarkers";
import { useStructureDisplayInfoQuery } from "@/features/map/hooks/useStructureDisplayInfo";
import type { SightingReport } from "@/features/intelligence/api/intelligenceApi";
import type { SightingDescriptionContext } from "@/features/intelligence/describeSightingReport";
import { useCurrentCampaignTurnQuery } from "../hooks/useCurrentCampaignTurn";
import { useCampaignPossibleActionsQuery } from "../hooks/useCampaignPossibleActions";
import { gamePlayersKey, useGamePlayersQuery } from "../hooks/useGamePlayers";
import EncounterDialog from "@/features/diplomacy/components/EncounterDialog";
import IntroductionCard from "@/features/diplomacy/components/IntroductionCard";
import { useEncounterDialog } from "@/features/diplomacy/hooks/useEncounterDialog";
import { useTileSustenanceQuery } from "@/features/map/hooks/useTileSustenance";
import { useTileSupportLevelsQuery } from "@/features/map/hooks/useTileSupportLevels";
import { useHoveredTileStore } from "@/features/map/hooks/useHoveredTileStore";
import TileSupportMarker from "./TileSupportMarker";

type ActivePanel = "unit-design" | null;

// One shared empty feed, so the notifications provider is not handed a fresh array — and made to rebuild its groups — on every render before the feed loads.
const NO_SIGHTING_REPORTS: SightingReport[] = [];
const NO_PLAYER_NOTIFICATIONS: PlayerNotification[] = [];

// The same trick for the outstanding actions, which are absent out of turn and while the first read is in flight. A fresh `[]` each render would also reset
// the provider's end-turn dismissals, which watch that array's identity.
const NO_POSSIBLE_ACTIONS: PossibleAction[] = [];

const NOBODY: readonly number[] = [];
const NO_GAME_PLAYERS: readonly GamePlayer[] = [];

function GameUI({ topOffset = 0 }: { topOffset?: number }) {
  const [activePanel, setActivePanel] = useState<ActivePanel>(null);
  const [sidePanelOpen, setSidePanelOpen] = useState(false);
  const [showMilitaryAdvisor, setShowMilitaryAdvisor] = useState(false);
  const [showScienceAdvisor, setShowScienceAdvisor] = useState(false);
  const [showDomesticAdvisor, setShowDomesticAdvisor] = useState(false);
  const [showForeignAdvisor, setShowForeignAdvisor] = useState(false);

  // Set once the player has been shown what they have outstanding, so the next press of End Turn ends the turn regardless. Disarmed again whenever
  // the turn ends or the player moves a force, because either makes the list they were shown out of date.
  const [endTurnArmed, setEndTurnArmed] = useState(false);

  // The tile the tile toolbar describes: the one the player last clicked, or where a moved force now stands. Held as
  // coordinates rather than the clicked cell, so the bar reads the live cell off the grid and stays correct when the tile
  // is explored (and its terrain revealed) while the bar is up.
  const [inspectedTileCoords, setInspectedTileCoords] = useState<{ x: number; y: number } | null>(null);

  // The settlement the manager dialog is open on, identified by its name — names are unique in the world. Null closes the dialog.
  const [managedSettlement, setManagedSettlement] = useState<{ id: number | null; name: string; tier: SettlementTier | null } | null>(null);

  // Who the introduction card is for. Empty closes it.
  const [introducedPlayerIds, setIntroducedPlayerIds] = useState<readonly number[]>(NOBODY);

  const queryClient = useQueryClient();

  const toolbarRef = useRef<HTMLDivElement | null>(null);
  const tileGridContainerRef = useRef<HTMLDivElement | null>(null);
  const toolbarBottomPx = useElementBottomPx(toolbarRef);

  const { openToast, toastElement } = useToast();

  // --- Game session / dialogs ---
  const { gameSelection, setGameSelection, gameId, playerId, activeDialog, setActiveDialog, closeGame } = useGameSession();
  const tilesEnabled = gameId != null && playerId != null;

  // --- Tools ---
  const {
    activeTool: visionActiveTool,
    selectedTile,
    setSelectedTile,
    visionRadius,
    setVisionRadius,
    visionLoadWholeMap,
    setVisionLoadWholeMap,
    showVisionSettings,
    setShowVisionSettings,
    toggleVisionTool,
    openVisionSettings,
    clearVision,
    sendVisionRequest,
  } = useVisionTool({ gameId, playerId, openToast });

  const assets = useAssetPanels({ gameId, playerId, enabled: tilesEnabled });
  const { closeAll: closeAssetPanels } = assets;

  const { battleMap, openBattleMap, closeBattleMap, isCheckingVision, toggleCheckVision } = useBattleMapView(gameId, tileGridContainerRef);
  const { data: battleMapTiles } = usePlayerBattleMapTilesQuery(gameId, playerId, tilesEnabled);

  // The campaign's panels close with its map, since the buttons that would close them are disabled until the player returns.
  const showBattleMap = useCallback(
    (map: OpenBattleMap) => {
      openBattleMap(map);
      closeAssetPanels();
      setActivePanel(null);
      setShowMilitaryAdvisor(false);
      setShowScienceAdvisor(false);
      setShowDomesticAdvisor(false);
      setShowForeignAdvisor(false);
      setShowVisionSettings(false);
    },
    [openBattleMap, closeAssetPanels, setShowVisionSettings],
  );

  // Flushed, so the campaign map is on screen and scrolled back before the caller pans or selects on it.
  const returnToCampaignMap = useCallback(() => {
    if (battleMap != null) {
      flushSync(closeBattleMap);
    }
  }, [battleMap, closeBattleMap]);

  const {
    selectedForces,
    selectedForceCount,
    selectedForceIds,
    selectedForceIdList,
    selectedForceTileKeys,
    forceSelectionTile,
    getVisibleForceId,
    chooseForce,
    selectForceFromTile,
    contextActionToolbarActions,
    getForceToStep,
    getStepToTile,
    onForceMoved,
    settlementDialogTier,
    closeSettlementDialog,
    replaceStructurePrompt,
    confirmReplaceStructure,
    closeReplaceStructureDialog,
    splitDialogUnits,
    closeSplitDialog,
    onForceSplit,
    manageResourcesDialogOpen,
    closeManageResourcesDialog,
    movementModePickerOpen,
    closeMovementModePicker,
    cancelActivityPrompt,
    cancelActivityError,
    isCancellingActivity,
    confirmCancelActivity,
    closeCancelActivityDialog,
  } = useForceSelection({ gameId, playerId, openToast, onIntroduced: setIntroducedPlayerIds, onOpenBattle: showBattleMap });

  const {
    encounter,
    error: encounterError,
    isPending: isEncounterPending,
    choose: chooseEncounterOption,
    dismiss: dismissEncounter,
    onForceStepped: reopenEncounters,
  } = useEncounterDialog({ gameId, playerId, enabled: tilesEnabled, openToast, onIntroduced: setIntroducedPlayerIds });

  // --- Movement (numpad, and hold-to-move on the map) ---
  const stepForce = useForceStepMutation(gameId, playerId, {
    onSuccess: (result) => {
      // The whole result goes to the selection: it carries the destination tile and everything standing on it, which is what
      // lets the selection bar re-point itself at where the force now is rather than where it set off from.
      //
      // The fog needs nothing here: the mutation has already written the step's tiles and observers into the tiles cache, and
      // both fog layers are derived from that cache.
      onForceMoved(result);

      void reopenEncounters();

      // The tile bar follows the force for the same reason the selection bar does: the two sit side by side, and a tile bar
      // still describing the tile the force left would contradict the forces listed next to it.
      setInspectedTileCoords({ x: result.xCoord, y: result.yCoord });

      // A step onto another player's forces starts a battle. The force can't move again until it's over, so say so now rather
      // than leaving the player to discover it from a refused step. The Battle button arrives on its own: the mutation has
      // already invalidated the toolbar's actions.
      if (result.startedBattle) {
        openToast("Battle has begun!", "warning");
      }

      // What the rivers did to the step, when any were involved. Worth saying because a river changes the price of a step without
      // changing anything the player can see on the tile they moved onto — so an unexplained 2 MP on flat grassland reads as a bug.
      // Raised after the battle toast, so the fighting stays the first thing they are told about.
      const riverMessage = describeRiverStep(result);

      if (riverMessage != null) {
        openToast(riverMessage, "info");
      }

      // The player has just changed what they have outstanding, so the list they were shown no longer stands and the turn should not end on the
      // strength of it. The notifications stay up — they are still the checklist being worked through — but End Turn goes back to checking first.
      setEndTurnArmed(false);
    },
    // The API writes its refusals to be read as they stand — which tile, and why it can't be entered — so they go straight to
    // the player rather than being reworded here.
    onError: (err) => openToast(err instanceof Error ? err.message : "That force could not move.", "danger"),
  });

  // Taken out of the mutation result on its own. The result is a fresh object on every render, but `mutate` keeps its identity, so the callbacks below
  // depend on it rather than on the result — otherwise the map's hold handler, and with it the whole tile grid, changed on every render of this page.
  const { mutate: mutateStepForce } = stepForce;

  const onNumpadStep = useCallback(
    (direction: MoveDirection) => {
      const force = getForceToStep();
      if (force == null) return;

      mutateStepForce({ unitInstanceId: force.id, direction });
    },
    [getForceToStep, mutateStepForce],
  );

  const onSingleForceOnly = useCallback(
    () => openToast("Forces move one at a time for now. Select a single force to move it.", "warning"),
    [openToast],
  );

  /**
   * Holding a tile orders the selected force onto it.
   *
   * The same single step the numpad makes, so only the eight tiles around the force are reachable. Holding anything further
   * away says so rather than silently doing nothing — the gesture worked, the order didn't. Ordering a march across the map
   * is a multi-turn move order, which is a separate mechanism.
   */
  const onTileHold = useCallback(
    (tile: TileCell) => {
      const plan = getStepToTile(tile);

      switch (plan.kind) {
        case "step":
          mutateStepForce({ unitInstanceId: plan.unitInstanceId, direction: plan.direction });
          break;
        case "multiple-selected":
          onSingleForceOnly();
          break;
        case "too-far":
          openToast("Forces can only be moved to a neighbouring tile for now.", "warning");
          break;
        // Holding with nothing selected, or holding the tile the force already stands on, is not a mistake worth
        // interrupting the player over — it just isn't a move.
        case "nothing-selected":
        case "already-here":
          break;
      }
    },
    [getStepToTile, onSingleForceOnly, openToast, mutateStepForce],
  );

  // --- Map data ---
  const { data: biomes } = useCampaignMapBiomesQuery();
  const { data: geographies } = useCampaignMapGeographiesQuery();

  // Stable array reference for TileGrid so its React.memo isn't defeated each render.
  const geographiesList = useMemo(() => geographies ?? [], [geographies]);

  const {
    data: tilesResponse,
    error: tilesError,
    isLoading: tilesLoading,
    isFetching: tilesFetching,
  } = usePlayerCampaignMapTilesQuery(gameId, playerId, tilesEnabled);
  // Read from the live map, because the selection holds its forces as they were when picked.
  const movementModeByForceId = useMemo(() => readMovementModes(tilesResponse?.tiles), [tilesResponse?.tiles]);
  const { data: unitDisplayLookup } = useUnitDisplayInfoQuery(gameId, gameId != null);
  const unitImageSrcByUnitTemplateId = unitDisplayLookup?.imageSrcByUnitTemplateId;
  const unitNameByUnitTemplateId = unitDisplayLookup?.nameByUnitTemplateId;
  // Read only while the dialog is open: what a patch holds falls as anyone takes from it, so the figures the player drags
  // against are fetched when they are about to act on them rather than kept warm behind every selection.
  const manageResourcesData = useManageResourcesDialogData(manageResourcesDialogOpen ? selectedForceIdList : null, unitImageSrcByUnitTemplateId);

  const takeResources = useTakeResourcesMutation(gameId ?? undefined, playerId ?? undefined, {
    onSuccess: (result) => openToast(describeTake(result), "success"),
    // The API writes its refusals to be read as they stand — a hold is overloaded, the forces have already moved — so they go
    // straight to the player rather than being reworded here.
    onError: (err) => openToast(err instanceof Error ? err.message : "Those resources could not be moved.", "danger"),
  });

  // --- Intelligence: what the player learned while they were not looking ---
  const { data: sightingReports } = useSightingReportsQuery(gameId, playerId, tilesEnabled);
  const { data: playerNotifications } = usePlayerNotificationsQuery(gameId, playerId, tilesEnabled);
  const { data: knownForces } = useKnownForcesQuery(gameId, playerId, tilesEnabled);
  const { data: knownStructures } = useKnownStructuresQuery(gameId, playerId, tilesEnabled);
  const { data: playerMapResources } = usePlayerMapResourcesQuery(gameId, playerId, tilesEnabled);
  const { data: playerTileAssets } = usePlayerTileAssetsQuery(gameId, playerId, tilesEnabled);
  const { data: currentCampaignTurn } = useCurrentCampaignTurnQuery(gameId, tilesEnabled);
  const { data: gamePlayers, isFetching: gamePlayersFetching } = useGamePlayersQuery(gameId, playerId, tilesEnabled);
  const { data: structureDisplayLookup } = useStructureDisplayInfoQuery(tilesEnabled);
  const structureNameByStructureId = structureDisplayLookup?.nameByStructureId;
  // The map's structure artwork is keyed on the catalogue code. A live structure carries its own, so this is only for the
  // last-known-structure markers, which carry an id alone.
  const structureCodeByStructureId = structureDisplayLookup?.codeByStructureId;

  // Reports carry ids, not names. The lookups are resolved here, at read time, so a renamed faction reads correctly in reports raised before the rename.
  const factionNameByPlayerId = useMemo(() => new Map((gamePlayers ?? []).map((player) => [player.playerId, player.factionName])), [gamePlayers]);
  const portraitPathByPlayerId = useMemo(() => new Map((gamePlayers ?? []).map((player) => [player.playerId, player.rulerPortraitPath])), [gamePlayers]);

  const ownPlayer = gamePlayers?.find((player) => player.playerId === playerId);
  const ownRuler = ownPlayer && `${ownPlayer.rulerTitle} ${ownPlayer.rulerName}`;

  // Empty until the players list has caught up with the introduction, which is what opens the card.
  const introducedPlayers = useMemo(() => (gamePlayers ?? []).filter((player) => introducedPlayerIds.includes(player.playerId)), [gamePlayers, introducedPlayerIds]);

  // One dialog at a time: the next encounter waits for the card, including while the card waits for the players list.
  const isIntroducing = introducedPlayers.length > 0 || (introducedPlayerIds.length > 0 && gamePlayersFetching);

  // These open by themselves mid-walk, so the next key press would otherwise march the force away from the question.
  useNumpadMovement({
    enabled: tilesEnabled && encounter == null && !isIntroducing,
    isMapHidden: battleMap != null,
    selectedForceCount,
    onStep: onNumpadStep,
    onUnsupportedSelection: onSingleForceOnly,
  });

  const closeIntroduction = useCallback(() => setIntroducedPlayerIds(NOBODY), []);

  const openIntroduction = useCallback(
    (introducedPlayerId: number) => {
      setIntroducedPlayerIds([introducedPlayerId]);

      // The introduction was somebody else's doing, so the list may have been read before it happened.
      if (gamePlayers?.some((player) => player.playerId === introducedPlayerId) !== true) {
        void queryClient.invalidateQueries({ queryKey: gamePlayersKey(gameId, playerId) });
      }
    },
    [gameId, gamePlayers, playerId, queryClient],
  );

  // What territory borders are drawn in. Players with no colour set are left out rather than given a placeholder, so the overlay
  // falls back to its own neutral and a missing colour reads as a gap instead of as somebody's territory.
  const factionColourByPlayerId = useMemo(
    () =>
      new Map(
        (gamePlayers ?? [])
          .filter((player) => player.factionColour != null)
          .map((player) => [player.playerId, player.factionColour as string]),
      ),
    [gamePlayers],
  );

  // Whoever the campaign queue is waiting on. Undefined while the players list loads, when no turn is open, and for somebody the player has not met.
  const currentTurnPlayer = useMemo(
    () => (currentCampaignTurn == null ? undefined : (gamePlayers ?? []).find((player) => player.playerId === currentCampaignTurn.playerId)),
    [currentCampaignTurn, gamePlayers],
  );

  const sightingDescriptionContext = useMemo<SightingDescriptionContext>(
    () => ({ unitNameByUnitTemplateId, factionNameByPlayerId, structureNameByStructureId }),
    [unitNameByUnitTemplateId, factionNameByPlayerId, structureNameByStructureId],
  );

  // Null while nobody is taking a turn, which draws every known-force marker fresh rather than fading them on a guess.
  const currentRoundNumber = currentCampaignTurn?.currentRoundNumber ?? null;

  // --- What the player still has outstanding this turn ---
  //
  // Asked for only while the open turn is this player's. Out of turn there is nothing they are being asked to do, and the server would answer an empty
  // list anyway, so the gate saves a round-trip rather than changing the answer.
  const isPlayersTurn = currentCampaignTurn != null && playerId != null && currentCampaignTurn.playerId === playerId;
  const { data: possibleActions } = useCampaignPossibleActionsQuery(gameId, playerId, tilesEnabled && isPlayersTurn);

  // What the notifications panel is built from: the server's answer as the game opened, or whatever the last End Turn check reported, whichever spoke
  // most recently — both write to the one cache. Empty out of turn, and empty while the first read is in flight.
  const endTurnActions = useMemo(
    () => (possibleActions ? [...possibleActions.possibleActions, ...possibleActions.forcesWithOrders] : NO_POSSIBLE_ACTIONS),
    [possibleActions],
  );

  // The grid, and the DTO-to-cell pairs it was built from, carried across rebuilds so unchanged tiles keep their object identity.
  // Rebuilt during render when either input changes, so the grid is never a frame behind them.
  type TileBuild = {
    gameSelection: typeof gameSelection;
    tilesResponse: typeof tilesResponse;
    grid: TileCell[][] | null;
    sourceByKey: TileCellSourceMap;
  };

  const buildTileGrid = (previousSources: TileCellSourceMap): TileBuild => {
    if (!gameSelection || !tilesResponse) {
      return { gameSelection, tilesResponse, grid: null, sourceByKey: previousSources };
    }

    const { grid, sourceByKey } = buildTiles2d(gameSelection.width, gameSelection.height, tilesResponse.tiles, previousSources);
    return { gameSelection, tilesResponse, grid, sourceByKey };
  };

  const [tileBuild, setTileBuild] = useState<TileBuild>(() => buildTileGrid(new Map()));
  let currentTileBuild = tileBuild;
  if (tileBuild.gameSelection !== gameSelection || tileBuild.tilesResponse !== tilesResponse) {
    currentTileBuild = buildTileGrid(tileBuild.sourceByKey);
    setTileBuild(currentTileBuild);
  }
  const tiles2d = currentTileBuild.grid;

  // The live half of the fog, derived from the observers the tiles cache is holding. Both the map load and a force step write
  // them there, so the map is never left showing whichever of the two spoke last.
  const { observedTileKeys } = useFogOfWar(tilesResponse?.observers);

  const { getTileBackground, isTileSelected, getTileTitle, getTileTerrainLabel } = useTileRendering({
    biomes,
    geographies,
    selectedTile,
    observedTileKeys,
    factionNameByPlayerId,
  });

  // Whether the inspected tile is in live sight. Only then is its sustenance asked for: the server discloses nothing about any other tile, since what is left
  // on a tile changes as anyone feeds on it and would give away where other players' forces have been.
  const isInspectedTileObserved = inspectedTileCoords != null && observedTileKeys.has(`${inspectedTileCoords.x},${inspectedTileCoords.y}`);

  // What the player could feed on at the inspected tile. Asked for per tile on selection and cached, rather than loaded for the whole map — see the hook.
  const { data: inspectedTileSustenance } = useTileSustenanceQuery(gameId, playerId, inspectedTileCoords, tilesEnabled && isInspectedTileObserved);

  // The MapResources on the player's map, grouped by tile once per read so both the grid and the toolbar are a lookup. Not narrowed by sight, unlike the
  // last-known markers further down: the server already sends what the player last saw on a tile out of sight.
  const mapResourcesByTileKey = useMemo(() => groupMapResourcesByTile(playerMapResources ?? []), [playerMapResources]);

  // One stable array per tile per read, so a memoised tile re-renders only when its piles do.
  const tileAssetsByTileKey = useMemo(() => {
    const byTileKey = new Map<string, TileAssetMarker[]>();

    for (const pile of playerTileAssets ?? []) {
      const key = `${pile.x},${pile.y}`;
      const markers = byTileKey.get(key) ?? [];

      markers.push({ assetId: pile.assetId, name: pile.displayName, iconPath: pile.iconPath, quantity: pile.quantity });
      byTileKey.set(key, markers);
    }

    return byTileKey;
  }, [playerTileAssets]);

  // What the tile toolbar draws. Looked up from the current grid on every rebuild rather than captured at click time, so a
  // tile explored under the bar (a force stepping next to it, say) shows its real terrain rather than the placeholder.
  const tileToolbarTile = useMemo<TileToolbarTile | null>(() => {
    if (inspectedTileCoords == null || tiles2d == null) {
      return null;
    }

    const cell = tiles2d[inspectedTileCoords.y]?.[inspectedTileCoords.x];
    if (cell == null) {
      return null;
    }

    // Sustenance is dropped the moment the tile leaves sight, rather than left showing whatever was cached while it was watched.
    const sustenance = isInspectedTileObserved ? (inspectedTileSustenance ?? null) : null;

    // Kept whether or not the tile is watched, for the reason the grouping above gives — but never for ground the player has never been to, which discloses
    // nothing about itself.
    const mapResources = cell.isExplored ? mapResourcesByTileKey.get(`${cell.x},${cell.y}`) : undefined;

    return { x: cell.x, y: cell.y, terrainLabel: getTileTerrainLabel(cell), sustenance, mapResources };
  }, [inspectedTileCoords, tiles2d, getTileTerrainLabel, isInspectedTileObserved, inspectedTileSustenance, mapResourcesByTileKey]);

  // The settlement the settlement bar draws, anyone's, built or building. Gated on live sight for the reason the double click below gives.
  const inspectedSettlement = useMemo<{ settlement: ObservedStructureTile; canOpen: boolean } | null>(() => {
    if (inspectedTileCoords == null || tiles2d == null || !isInspectedTileObserved) {
      return null;
    }

    const cell = tiles2d[inspectedTileCoords.y]?.[inspectedTileCoords.x];
    const settlement = cell?.structures?.find((structure) => structure.settlementName != null);
    if (cell == null || settlement == null) {
      return null;
    }

    return { settlement, canOpen: ownedSettlementOnTile(cell, playerId) != null };
  }, [inspectedTileCoords, tiles2d, isInspectedTileObserved, playerId]);

  // --- Hover marker: could the hovered tile feed the selected forces? ---
  // Where the pointer is, held outside React state so hovering never re-renders this page or the grid — only the marker subscribes to it. The store's
  // setter keeps one identity, so the grid's hover handler never changes.
  const hoveredTileStore = useHoveredTileStore();
  const onTileHover = useCallback((tile: TileCell | null) => hoveredTileStore.set(tile == null ? null : { x: tile.x, y: tile.y }), [hoveredTileStore]);

  // The support level and turns of every observed tile for the selection, asked for once per selection so the marker is a lookup rather than a request per hover.
  const { data: supportByTileKey } = useTileSupportLevelsQuery(gameId, playerId, tilesEnabled ? selectedForceIdList : []);

  // Built here and memoised because it is the grid's child: the grid is memoised, and a fresh element on every render of this page would re-render the whole
  // grid with it. It only changes when the levels, the sight or the selection does — all of which re-render the grid's tiles anyway.
  const tileSupportMarker = useMemo(
    () =>
      selectedForceIdList.length === 0 ? null : (
        <TileSupportMarker
          hoveredTileStore={hoveredTileStore}
          supportByTileKey={supportByTileKey}
          observedTileKeys={observedTileKeys}
          selectedForceTileKeys={selectedForceTileKeys}
        />
      ),
    [selectedForceIdList, hoveredTileStore, supportByTileKey, observedTileKeys, selectedForceTileKeys],
  );

  // Stable per-tile predicate for the grid, so its memoised tiles only re-render when what the player can see actually changes.
  const isTileObserved = useCallback((tile: TileCell) => observedTileKeys.has(`${tile.x},${tile.y}`), [observedTileKeys]);

  // Last-known-position markers, grouped by tile once per change rather than searched per tile. Tiles under live sight are left out, so a marker is never
  // drawn beside what the player can plainly see is really there. Each tile's array keeps its identity until the known forces or the sight change, which is
  // what lets the memoised tiles skip re-rendering.
  const knownForcesByTileKey = useMemo(() => groupKnownForcesByUnobservedTile(knownForces ?? [], observedTileKeys), [knownForces, observedTileKeys]);

  const getKnownForces = useCallback((tile: TileCell) => knownForcesByTileKey.get(`${tile.x},${tile.y}`), [knownForcesByTileKey]);

  // The same, for what the player last saw standing on a tile. Grouped separately from the forces so a tile whose remembered force changes does not also
  // re-render its remembered structure.
  const knownStructuresByTileKey = useMemo(() => groupKnownStructuresByUnobservedTile(knownStructures ?? [], observedTileKeys), [knownStructures, observedTileKeys]);

  const getKnownStructures = useCallback((tile: TileCell) => knownStructuresByTileKey.get(`${tile.x},${tile.y}`), [knownStructuresByTileKey]);

  // Grouped further up, because the tile toolbar reads it too.
  const getMapResources = useCallback((tile: TileCell) => mapResourcesByTileKey.get(`${tile.x},${tile.y}`), [mapResourcesByTileKey]);
  const getTileAssets = useCallback((tile: TileCell) => tileAssetsByTileKey.get(`${tile.x},${tile.y}`), [tileAssetsByTileKey]);

  const hasInspectedBattleMap =
    inspectedTileCoords != null && battleMapTiles?.some((tile) => tile.x === inspectedTileCoords.x && tile.y === inspectedTileCoords.y) === true;

  // --- Map panning (used by the notifications panel) ---
  const panMapTo = useCallback((x: number, y: number) => {
    returnToCampaignMap();

    const el = tileGridContainerRef.current;
    if (!el) return;

    const tileCenterX = x * TILE_SIZE_PX + TILE_SIZE_PX / 2;
    const tileCenterY = y * TILE_SIZE_PX + TILE_SIZE_PX / 2;

    const hasInternalHScroll = el.scrollWidth > el.clientWidth;
    const hasInternalVScroll = el.scrollHeight > el.clientHeight;

    if (hasInternalHScroll || hasInternalVScroll) {
      // Container is height/width-constrained and scrolls internally.
      const maxLeft = Math.max(0, el.scrollWidth - el.clientWidth);
      const maxTop = Math.max(0, el.scrollHeight - el.clientHeight);
      el.scrollTo({
        left: Math.max(0, Math.min(maxLeft, tileCenterX - el.clientWidth / 2)),
        top: Math.max(0, Math.min(maxTop, tileCenterY - el.clientHeight / 2)),
        behavior: "smooth",
      });
    } else {
      // Container expands to its content (no internal scroll) — the window scrolls instead.
      const rect = el.getBoundingClientRect();
      const absLeft = rect.left + window.scrollX + tileCenterX;
      const absTop = rect.top + window.scrollY + tileCenterY;
      window.scrollTo({
        left: Math.max(0, absLeft - window.innerWidth / 2),
        top: Math.max(0, absTop - window.innerHeight / 2),
        behavior: "smooth",
      });
    }
  }, [returnToCampaignMap]);

  const openNotificationDialog = useCallback(
    (dialog: "unit-orders" | "trade" | "city" | "research") => {
      // Research is the first of these with somewhere to go. The rest still toast, because the screens they would open
      // do not exist yet.
      //
      // Opened rather than toggled: the notification is a request to see the advisor, and a toggle would close it again
      // for a player who already had it up. The setter goes straight in rather than through the toggle callbacks below,
      // which are declared after this one.
      if (dialog === "research") {
        returnToCampaignMap();
        setShowScienceAdvisor(true);
        return;
      }

      openToast(`Open dialog: ${dialog}`, "info");
    },
    [openToast, returnToCampaignMap],
  );

  // Selects the notified force on its tile, exactly as clicking that force in the selection bar would after clicking the tile.
  const selectNotifiedForce = useCallback(
    (x: number, y: number, forceId: number) => {
      const cell = tiles2d?.[y]?.[x];
      if (cell == null) {
        return;
      }

      // The selection works in unit ids, and any unit of a Command selects the whole of it.
      const unitId = cell.forces?.find((unit) => unit.commandId === forceId)?.id;

      returnToCampaignMap();
      selectForceFromTile(cell, unitId);
      setInspectedTileCoords({ x, y });
    },
    [tiles2d, returnToCampaignMap, selectForceFromTile],
  );

  const openNotifiedBattleMap = useCallback((x: number, y: number) => showBattleMap({ x, y, unitId: null }), [showBattleMap]);

  // --- Tile click: vision + force selection + tile toolbar ---
  const onTileClick = useCallback(
    (t: TileCell) => {
      if (visionActiveTool === "vision") {
        setSelectedTile({ x: t.x, y: t.y });
        sendVisionRequest(t.x, t.y);
      }

      selectForceFromTile(t);

      // Every click points the tile toolbar at the clicked tile, whether or not anything stands on it.
      setInspectedTileCoords({ x: t.x, y: t.y });
    },
    [visionActiveTool, setSelectedTile, sendVisionRequest, selectForceFromTile],
  );

  // --- Tile double click: open the battle there, or else the player's own settlement ---
  // Gated on live sight: the tiles cache keeps whatever was last seen, which may no longer be there.
  const openSettlementManager = useCallback((settlement: ObservedStructureTile) => {
    if (settlement.settlementName != null) {
      setManagedSettlement({ id: settlement.settlementId, name: settlement.settlementName, tier: settlement.settlementTier });
    }
  }, []);

  const onTileDoubleClick = useCallback(
    (t: TileCell) => {
      if (!isTileObserved(t)) {
        return;
      }

      const target = tileDoubleClickTarget(t, playerId);

      switch (target.kind) {
        case "battle":
          showBattleMap({ x: t.x, y: t.y, unitId: target.unitId });
          break;
        case "othersBattle":
          openToast("You're not part of this battle", "warning");
          break;
        case "settlement":
          openSettlementManager(target.settlement);
          break;
        case "nothing":
          break;
      }
    },
    [isTileObserved, playerId, showBattleMap, openToast, openSettlementManager],
  );

  const closeSettlementManager = useCallback(() => setManagedSettlement(null), []);

  // --- Toolbar wiring ---
  const openOpenGame = useCallback(() => setActiveDialog("openGame"), [setActiveDialog]);
  const toggleUnitDesign = useCallback(() => setActivePanel((p) => (p === "unit-design" ? null : "unit-design")), []);
  const toggleMilitaryAdvisor = useCallback(() => setShowMilitaryAdvisor((shown) => !shown), []);
  const closeMilitaryAdvisor = useCallback(() => setShowMilitaryAdvisor(false), []);
  const toggleScienceAdvisor = useCallback(() => setShowScienceAdvisor((shown) => !shown), []);
  const closeScienceAdvisor = useCallback(() => setShowScienceAdvisor(false), []);
  const toggleDomesticAdvisor = useCallback(() => setShowDomesticAdvisor((shown) => !shown), []);
  const closeDomesticAdvisor = useCallback(() => setShowDomesticAdvisor(false), []);
  const toggleForeignAdvisor = useCallback(() => setShowForeignAdvisor((shown) => !shown), []);
  const closeForeignAdvisor = useCallback(() => setShowForeignAdvisor(false), []);

  // Dismiss the advisors and the end-turn prompt when the game closes — their toolbar buttons
  // are disabled without an open game, so an already-open dialog would otherwise be left showing stale,
  // unreopenable state. Watching `gameSelection` rather than hooking `closeGame` covers any future path
  // that clears it.
  const [dismissedForSelection, setDismissedForSelection] = useState(gameSelection);
  if (gameSelection !== dismissedForSelection) {
    setDismissedForSelection(gameSelection);
    if (gameSelection == null) {
      setShowMilitaryAdvisor(false);
      setShowScienceAdvisor(false);
      setShowDomesticAdvisor(false);
      setShowForeignAdvisor(false);
      // The panel empties on its own — its query is disabled without a game — so only the arming needs clearing here.
      setEndTurnArmed(false);
      // Coordinates from one game mean nothing in the next, whose map may not even be the same size.
      setInspectedTileCoords(null);
      // Nor does a settlement from the game just closed.
      setManagedSettlement(null);
      setIntroducedPlayerIds(NOBODY);
    }
  }

  // --- End turn ---
  const endTurn = useEndTurnMutation(gameId, playerId, {
    onSuccess: (outcome) => {
      if (outcome.turnEnded) {
        // Disarm, so nothing carries over into a turn where it was never checked. The panel is emptied by the mutation, which drops the outstanding
        // actions from the cache along with everything else the end of a turn invalidates.
        setEndTurnArmed(false);
        openToast(outcome.roundEnded ? "Turn ended. A new round has begun." : "Turn ended.", "success");
        return;
      }

      // The turn is still running. The server has reported what the player could still do — the mutation has already written that into the cache the
      // panel reads — so all that is left here is to arm the next press of End Turn as the one that ends it.
      setEndTurnArmed(true);

      const count = outcome.possibleActions.length;
      openToast(
        count === 1
          ? "One thing still needs your attention. Press End Turn again to end anyway."
          : `${count} things still need your attention. Press End Turn again to end anyway.`,
        "warning",
      );
    },
    // The API writes its refusals to be read as they stand, so they go straight to the player rather than being reworded here.
    onError: (err) => openToast(err instanceof Error ? err.message : "Your turn could not be ended.", "danger"),
  });

  // One button, two meanings. Unarmed it asks the server to check first, and anything outstanding comes back to fill the notifications panel; armed
  // it means the player has read that list and wants the turn ended regardless.
  const onEndTurn = useCallback(() => endTurn.mutate(endTurnArmed), [endTurn, endTurnArmed]);

  // Remove in F-18. Ends the turn and brings the client back up as the next player, so one developer can play every seat.
  const [shownBattleTurn, setShownBattleTurn] = useState<ShownBattleTurn | null>(null);
  const { endTurnAndSwitchPlayer, endRoundAndReturnToPlayer, isSwitching } = useDevEndTurnSwitch({
    openToast,
    battle: battleMap && shownBattleTurn ? { battleId: shownBattleTurn.battleId, x: battleMap.x, y: battleMap.y } : null,
    onReopenBattleMap: showBattleMap,
  });

  const unitDesignOpen = activePanel === "unit-design";

  const toolBarGroups = useGameToolbar({
    gameOpen: gameSelection != null,
    battleMapOpen: battleMap != null,
    onOpenGame: openOpenGame,
    onCloseGame: closeGame,
    onClearVision: clearVision,
    visionActive: visionActiveTool === "vision",
    onToggleVision: toggleVisionTool,
    onOpenVisionSettings: openVisionSettings,
    checkBattleVisionActive: isCheckingVision,
    onToggleCheckBattleVision: toggleCheckVision,
    assetMetaCategories: assets.metaCategories,
    openAssetMetaCategoryCode: assets.openMetaCategoryCode,
    onToggleAssetPanel: assets.toggleAssetPanel,
    unitDesignActive: unitDesignOpen,
    onToggleUnitDesign: toggleUnitDesign,
    onEndTurn,
    militaryAdvisorActive: showMilitaryAdvisor,
    onToggleMilitaryAdvisor: toggleMilitaryAdvisor,
    scienceAdvisorActive: showScienceAdvisor,
    onToggleScienceAdvisor: toggleScienceAdvisor,
    domesticAdvisorActive: showDomesticAdvisor,
    onToggleDomesticAdvisor: toggleDomesticAdvisor,
    foreignAdvisorActive: showForeignAdvisor,
    onToggleForeignAdvisor: toggleForeignAdvisor,
    // Remove in F-18.
    onEndTurnAndSwitchPlayer: endTurnAndSwitchPlayer,
    onEndRoundAndReturnToPlayer: endRoundAndReturnToPlayer,
    devSwitchInProgress: isSwitching,
    shownBattleTurn,
  });

  return (
    <NotificationsProvider
      endTurnActions={endTurnActions}
      sightingReports={sightingReports ?? NO_SIGHTING_REPORTS}
      sightingDescriptionContext={sightingDescriptionContext}
      playerNotifications={playerNotifications ?? NO_PLAYER_NOTIFICATIONS}
      unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
      portraitPathByPlayerId={portraitPathByPlayerId}>
      <div className="flex flex-col" style={{ minHeight: "100vh", paddingRight: sidePanelOpen ? "20vw" : undefined }}>
        <div ref={toolbarRef} className="fixed left-0 right-0 z-(--z-game-toolbar)" style={{ top: topOffset }}>
          <ToolBar
            groups={toolBarGroups}
            trailing={
              <CurrentTurnRulerIndicator
                portraitPath={currentTurnPlayer?.rulerPortraitPath ?? null}
                // The turn's own faction name stands in while the players list loads, and for somebody not met, whom the server has already renamed.
                rulerLabel={currentTurnPlayer?.rulerLabel ?? currentCampaignTurn?.factionName ?? null}
              />
            }
          />
        </div>
        {/* Spacer so content doesn't slide under the fixed toolbar (toolbar height only, tab strip is handled by App) */}
        <div style={{ height: Math.max(0, toolbarBottomPx - topOffset) }} />

        {/* Everything that floats over the map. A game panel covers it, so it is made inert while one is open. */}
        <div inert={unitDesignOpen}>
          {gameSelection != null && battleMap == null && (
            <NotificationsHost
              toolbarBottomPx={toolbarBottomPx}
              onPanTo={panMapTo}
              onOpenDialog={openNotificationDialog}
              onSelectForce={selectNotifiedForce}
              onOpenIntroduction={openIntroduction}
              onOpenBattleMap={openNotifiedBattleMap}
              onPanelOpenChange={setSidePanelOpen}
            />
          )}

          {assets.openMetaCategory != null && (
            <AssetPanel
              overlayRef={assets.overlayRef}
              top={assets.overlayTop}
              left={assets.overlayLeft}
              categories={assets.openCategories}
              isClickable={assets.openPanelIsClickable}
              onReorderGroupTickers={assets.reorderGroupTickers}
              onClickAsset={assets.openAssetManager}
            />
          )}

          {/* The bars stack in one fixed column, so the bottom row sits under the action toolbar without either needing
              to know the other's height. The bottom row puts the tile bar on the left, then the settlement bar when the
              tile has a settlement in sight, then the force selection bar, centred together.

              Mounted while anything is selected, the selection bar has a tile to offer, *or* the tile bar has a tile to
              describe. The second condition matters: ctrl+clicking the last selected force empties the selection, and if
              the dock unmounted on that the bar would vanish out from under the cursor that was clicking in it, leaving the
              player to go back to the map to recover it. With a tile still set, the bar stays and the action toolbar
              simply empties. The third is what lets a tile with no forces on it still show the tile bar on its own.

              Left out over a battle map, whose selection is its own. */}
          {battleMap == null && (selectedForces.length > 0 || forceSelectionTile != null || tileToolbarTile != null) && (
            <div className="command-dock">
              {movementModePickerOpen && (
                <SelectedForceMovementModePicker
                  gameId={gameId ?? undefined}
                  playerId={playerId ?? undefined}
                  selectedForceIds={selectedForceIdList}
                  movementModeByForceId={movementModeByForceId}
                  onClose={closeMovementModePicker}
                />
              )}
              <ContextActionToolbar visible={contextActionToolbarActions.length > 0} actions={contextActionToolbarActions} />
              <div className="command-dock__row">
                <TileToolbar
                  tile={tileToolbarTile}
                  onViewBattleMap={hasInspectedBattleMap && inspectedTileCoords != null ? () => showBattleMap({ ...inspectedTileCoords, unitId: null }) : undefined}
                />
                <SettlementSelectionToolbar
                  settlement={inspectedSettlement?.settlement ?? null}
                  canOpen={inspectedSettlement?.canOpen ?? false}
                  onOpen={openSettlementManager}
                />
                <ForceSelectionToolbar
                  visible={forceSelectionTile != null}
                  tile={forceSelectionTile}
                  selectedForceIds={selectedForceIds}
                  unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
                  unitNameByUnitTemplateId={unitNameByUnitTemplateId}
                  movementModeByForceId={movementModeByForceId}
                  onSelect={chooseForce}
                />
              </div>
            </div>
          )}
        </div>

        <VisionSettingsOffcanvas
          show={showVisionSettings}
          onHide={() => setShowVisionSettings(false)}
          visionRadius={visionRadius}
          setVisionRadius={setVisionRadius}
          visionLoadWholeMap={visionLoadWholeMap}
          setVisionLoadWholeMap={setVisionLoadWholeMap}
        />

        <OpenGameDialog
          show={activeDialog === "openGame"}
          onClose={() => setActiveDialog(null)}
          onOpenGame={async (game) => {
            setActiveDialog(null);
            try {
              // Swap the user token for a game token before loading the game, so protected
              // endpoints read this game + player straight from the token.
              //
              // That swap is also the only trustworthy answer to "which player am I here": the server
              // resolved it from the account the token proved. The dialog's listing is a public lobby
              // showing every ruler in the game, so taking the player from the row that was clicked
              // would let whoever is logged in drive whichever ruler they happened to pick.
              const entered = await enterGame(game.gameId);

              if (entered.gameId == null || entered.playerId == null || entered.playerId !== game.yourPlayerId) {
                // The token names a player the row doesn't — an inactive slot, say — so there is no ruler
                // label or campaign offset to draw the board with. Say so rather than opening the map
                // under a guessed identity.
                openToast("You do not hold an active player slot in that game.", "danger");
                return;
              }

              // Identity (gameId, playerId) comes from the token; the rest is display detail off the listing,
              // trusted only because the token has just agreed it names the same player.
              setGameSelection({
                gameId: entered.gameId,
                gameName: game.gameName,
                width: game.mapWidth,
                height: game.mapHeight,
                playerId: entered.playerId,
                rulerLabel: game.yourRulerLabel,
                campaignOffsetId: game.yourCampaignOffsetId,
              });

              openToast(`Opened "${game.gameName}" as ${game.yourRulerLabel}`, "success");
            } catch (err) {
              openToast(err instanceof Error ? err.message : "Could not enter that game.", "danger");
            }
          }}
        />

        <AssetManagerDialog
          gameId={gameId ?? undefined}
          playerId={playerId ?? undefined}
          show={assets.showAssetManager}
          onClose={() => assets.setShowAssetManager(false)}
          tickers={assets.manageableTickers}
          selectedAssetId={assets.assetManagerSelectedId}
          onSelectAsset={assets.setAssetManagerSelectedId}
          onCommit={(changes, tradePartners) => {
            console.log("[GameUI] AssetManager changes committed:", changes);
            console.log("[GameUI] AssetManager trade partners committed:", tradePartners);
          }}
        />

        <MilitaryAdvisorDialog show={showMilitaryAdvisor} onClose={closeMilitaryAdvisor} />

        {/* The ids only scope the research query's cache; the request itself takes the game and player from the game token. */}
        <ScienceAdvisorDialog show={showScienceAdvisor} onClose={closeScienceAdvisor} gameId={gameId ?? undefined} playerId={playerId ?? undefined} />

        <DomesticAdvisorDialog show={showDomesticAdvisor} onClose={closeDomesticAdvisor} />
        <ForeignAdvisorDialog show={showForeignAdvisor} onClose={closeForeignAdvisor} players={gamePlayers ?? NO_GAME_PLAYERS} playerId={playerId ?? undefined} />

        {/* Opens by itself. Keyed on the tile, so moving on to the next encounter moves focus into it. */}
        <EncounterDialog
          key={encounter?.campaignMapTileId}
          encounter={isIntroducing ? null : encounter}
          factionNameByPlayerId={factionNameByPlayerId}
          onChoose={chooseEncounterOption}
          onDismiss={dismissEncounter}
          isPending={isEncounterPending}
          error={encounterError}
        />

        <IntroductionCard players={introducedPlayers} onClose={closeIntroduction} />

        {/* Opened when founding a camp or village would replace a structure already on the tile, before anything else is asked. */}
        <ReplaceStructureDialog
          current={replaceStructurePrompt?.current ?? null}
          proposed={replaceStructurePrompt?.proposed ?? null}
          onConfirm={confirmReplaceStructure}
          onCancel={closeReplaceStructureDialog}
        />

        {/* Opened from the Create Village button, and from any other tier the player names. Only ever offered for a
            single-force selection, so the settler is selectedForces[0] — a settlement takes one name, and a second force has
            nowhere to go. An unnamed tier never reaches here: useForceSelection founds a camp straight from its button. */}
        <CreateSettlementDialog
          show={settlementDialogTier != null}
          gameId={gameId ?? undefined}
          playerId={playerId ?? undefined}
          tier={settlementDialogTier}
          unitInstanceId={selectedForces[0]?.id ?? null}
          onClose={closeSettlementDialog}
          onFounded={(result) => openToast(describeFounding(result), "success")}
        />

        {/* Opened by double-clicking a tile one of the player's own settlements stands on. A shell: its pages are placeholders
            until there is a settlement endpoint to fill them from. */}
        <SettlementManagerDialog
          show={managedSettlement != null}
          settlementName={managedSettlement?.name ?? null}
          settlementTier={managedSettlement?.tier ?? null}
          settlementId={managedSettlement?.id ?? null}
          gameId={gameId ?? undefined}
          playerId={playerId ?? undefined}
          factionColourByPlayerId={factionColourByPlayerId}
          factionNameByPlayerId={factionNameByPlayerId}
          onClose={closeSettlementManager}
          onUnitRecruited={openToast}
        />

        {/* Opened from the Split Force button on the context action toolbar. */}
        <SplitSelectedForceDialog
          units={splitDialogUnits}
          forceName={splitDialogUnits?.[0]?.forceName}
          commandId={splitDialogUnits?.[0]?.commandId}
          gameId={gameId ?? undefined}
          playerId={playerId ?? undefined}
          onClose={closeSplitDialog}
          onSplit={(message) => {
            openToast(message, "success");
            onForceSplit();
          }}
        />

        {/* Opened from the Manage Cargo button on the context action toolbar. The plan is a destination — what each force
            should finish holding — and the server works out who hands to whom and what comes off the tile. It closes on
            Confirm and reports itself in a toast, since the outcome may differ from the plan: the quantities the player
            dragged against are their own estimates of the patches. */}
        <ManageResourcesDialog
          show={manageResourcesDialogOpen}
          tileAssets={manageResourcesData.tileAssets}
          forces={manageResourcesData.forces}
          dropsIntoSettlement={manageResourcesData.dropsIntoSettlement}
          isLoading={manageResourcesData.isLoading}
          errorMessage={manageResourcesData.errorMessage}
          onClose={closeManageResourcesDialog}
          onConfirm={(plan) => {
            takeResources.mutate({
              forces: plan.forces.map((force) => ({
                unitInstanceId: force.forceId,
                carrying: force.carrying.map((stack) => ({ assetId: stack.assetId, quantity: stack.quantity })),
              })),
            });
            closeManageResourcesDialog();
          }}
        />

        {/* Opened from the cancel button a force gets while it is engaged in something, such as building a settlement. */}
        <ConfirmDialog
          open={cancelActivityPrompt != null}
          title={cancelActivityPrompt?.label}
          message={cancelActivityPrompt?.message}
          confirmLabel={cancelActivityPrompt?.label}
          cancelLabel="Go back"
          error={cancelActivityError}
          busy={isCancellingActivity}
          onConfirm={confirmCancelActivity}
          onCancel={closeCancelActivityDialog}
        />

        {toastElement}

        {unitDesignOpen && (
          <div className="fixed inset-x-0 bottom-0 z-(--z-game-panel) flex flex-col" style={{ top: toolbarBottomPx }}>
            <UnitDesigner
              onClose={() => setActivePanel(null)}
              onSaveSuccess={(msg) => openToast(msg, "success")}
              onSaveError={(msg) => openToast(msg, "danger")}
            />
          </div>
        )}

        <div className="flex flex-col grow min-h-0" inert={unitDesignOpen}>
          {battleMap != null && (
            <BattleMapScreen
              key={`${battleMap.x},${battleMap.y}`}
              gameId={gameId}
              playerId={playerId}
              tile={battleMap}
              initialUnitId={battleMap.unitId}
              isCheckingVision={isCheckingVision}
              isCovered={encounter != null || isIntroducing || unitDesignOpen}
              openToast={openToast}
              toolbarBottomPx={toolbarBottomPx}
              ruler={ownRuler}
              factionNameByPlayerId={factionNameByPlayerId}
              unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
              unitNameByUnitTemplateId={unitNameByUnitTemplateId}
              onClose={closeBattleMap}
              onSidePanelOpenChange={setSidePanelOpen}
              onBattleTurnChange={setShownBattleTurn}
            />
          )}

          {!unitDesignOpen && (
            // Hidden rather than unmounted under a battle map, so returning does not draw the whole map again.
            <div className="mt-3" hidden={battleMap != null}>
              {gameSelection == null ? (
                <Alert variant="secondary" className="mb-0">
                  No game opened. Use <strong>Game → Open</strong>.
                </Alert>
              ) : (
                <>
                  <div className="flex items-center justify-between mb-2">
                    {(tilesLoading || tilesFetching) && (
                      <div className="flex items-center gap-2 text-slate-500">
                        <Spinner size="sm" />
                        <span>Loading tiles...</span>
                      </div>
                    )}
                  </div>

                  {tilesError && <Alert variant="danger">Failed to load tiles: {tilesError.message}</Alert>}

                  {tiles2d && (
                    <TileGrid
                      width={gameSelection.width}
                      height={gameSelection.height}
                      tiles2d={tiles2d}
                      geographies={geographiesList}
                      containerRef={tileGridContainerRef}
                      selectedForceIds={selectedForceIds}
                      unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
                      getVisibleForceId={getVisibleForceId}
                      isTileObserved={isTileObserved}
                      factionColourByPlayerId={factionColourByPlayerId}
                      getKnownForces={getKnownForces}
                      getMapResources={getMapResources}
                      getTileAssets={getTileAssets}
                      getKnownStructures={getKnownStructures}
                      currentRoundNumber={currentRoundNumber}
                      structureCodeByStructureId={structureCodeByStructureId}
                      onTileClick={onTileClick}
                      onTileDoubleClick={onTileDoubleClick}
                      onTileHold={onTileHold}
                      onTileHover={onTileHover}
                      getTileBackground={getTileBackground}
                      isTileHighlighted={isTileSelected}
                      getTileTitle={getTileTitle}>
                      {tileSupportMarker}
                    </TileGrid>
                  )}
                </>
              )}
            </div>
          )}
        </div>
      </div>
    </NotificationsProvider>
  );
}

export default GameUI;
