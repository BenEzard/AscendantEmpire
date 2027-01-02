import { useCallback, useMemo, useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useMakeContactMutation } from "@/features/diplomacy/hooks/useMakeContact";
import type { CampaignMapTilesResponse } from "@/features/map/api/playerCampaignMapApi";
import type { StructureDisplayInfoDto } from "@/features/map/api/structureDisplayApi";
import type { ObservedForceTile, TileCell } from "@/features/map/components/TileTypes";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { structureDisplayInfoKey, type StructureDisplayLookup } from "@/features/map/hooks/useStructureDisplayInfo";
import { groupUnitsIntoForces, isSameForce } from "@/features/map/util/commandForces";
import { findReplacedStructure } from "@/features/map/util/findReplacedStructure";
import type { ForceSelectionToolbarTile } from "../components/ForceSelectionToolbar";
import type { ContextActionToolbarAction } from "../components/ContextActionToolbar";
import { getForceActionIcon, getForceActionLabel } from "../components/forceActionRegistry";
import { useForceContextActionsQuery } from "./useForceContextActions";
import type { ForceContextAction } from "../api/forceContextActionsApi";
import type { CancelForceActivityResult } from "../api/cancelForceActivityApi";
import { useCancelForceActivityMutation } from "./useCancelForceActivity";
import type { OpenBattleMap } from "./useBattleMapView";
import { useInitiateBattleMutation } from "./useInitiateBattle";
import { isNamedTier, STRUCTURE_CODE_BY_TIER, type FoundableSettlementTier } from "../api/settleForceApi";
import { describeFounding, useSettleForceMutation } from "./useSettleForce";
import type { MoveDirection, StepForceResponse } from "../api/forceMovementApi";
import { directionBetween } from "@/features/map/util/mapDirections";
import type { ToastVariant } from "@/hooks/useToast";

/**
 * What holding a tile should do with the current selection.
 *
 * A verdict rather than an action, so the hook stays responsible for what is selected and where it stands, and the caller
 * stays responsible for the request and for what to tell the player.
 */
export type StepPlan =
  | { kind: "step"; unitInstanceId: number; direction: MoveDirection }
  /** Nothing selected — the gesture means nothing, so say nothing. */
  | { kind: "nothing-selected" }
  /** The selection holds several forces, and moving an arbitrary one of them would be a surprise. */
  | { kind: "multiple-selected" }
  /** The held tile is where the force already stands. */
  | { kind: "already-here" }
  /** The held tile is not one of the eight neighbours. */
  | { kind: "too-far" };

function getTileKey(x: number, y: number): string {
  return `${x},${y}`;
}

/**
 * Returns the force with the highest number of healthy troops (the default
 * display-on-tile), or null if the array is empty.
 */
function getForceWithMaxHealthy(forces: ObservedForceTile[]): ObservedForceTile | null {
  if (forces.length === 0) return null;

  let strongestForce = forces[0];
  for (const force of forces.slice(1)) {
    if (force.healthyTroops > strongestForce.healthyTroops) {
      strongestForce = force;
    }
  }

  return strongestForce;
}

/** What the cancel-activity dialog is asking about: which force, and the backend's wording for what it is doing. */
export interface CancelActivityPrompt {
  forceId: number;
  label: string;
  message: string;
}

/** What the replace-structure dialog is asking about, and the founding to carry on with if the player agrees. */
export interface ReplaceStructurePrompt {
  unitInstanceId: number;
  tier: FoundableSettlementTier;
  current: StructureDisplayInfoDto;
  proposed: StructureDisplayInfoDto;
}

interface UseForceSelectionOptions {
  gameId: number | undefined;
  playerId: number | undefined;
  openToast: (message: string, variant?: ToastVariant) => void;
  /** Told who the player was introduced to, once the selection has made contact. */
  onIntroduced: (playerIds: readonly number[]) => void;
  /** Opens the battle map a selected force is fighting on. */
  onOpenBattle: (battle: OpenBattleMap) => void;
}

/**
 * Owns the player's force selection: which forces are selected, which force is shown per tile, and the
 * force-selection bar shown for the player's forces on the selected tile. Also derives the context-action toolbar actions
 * for the selection.
 */
export function useForceSelection({ gameId, playerId, openToast, onIntroduced, onOpenBattle }: UseForceSelectionOptions) {
  const queryClient = useQueryClient();

  // A list rather than a single force: the selection bar is a multi-select (ctrl/⌘+click). Ordered by the
  // click that added each one, which is what makes "the force just clicked" a meaningful notion below.
  //
  // Held as units, so a selected Command is all of its units.
  const [selectedForces, setSelectedForces] = useState<ObservedForceTile[]>([]);
  const [visibleForceIdsByTile, setVisibleForceIdsByTile] = useState<Record<string, number>>({});

  // Where each force we've seen selected is standing. ObservedForceTile carries no coordinates of its own — it is what was
  // found *on* a tile — so working out which direction a held tile lies in needs the origin recorded separately. Written
  // wherever a force is picked up (from the map or from the bar) and again when one moves.
  const [tileByForceId, setTileByForceId] = useState<Record<number, { x: number; y: number }>>({});

  // The tile whose forces the selection bar is offering. Set whenever the player has at least one force standing on the
  // clicked tile — a lone force still gets the bar, so its strength and movement are on show and it can be ctrl+clicked off
  // and on again like any other entry.
  const [forceSelectionTile, setForceSelectionTile] = useState<ForceSelectionToolbarTile | null>(null);

  // Which settlement tier the create-settlement dialog was opened for, or null while it is closed. Held here rather than in GameUI
  // because a toolbar action opens it, and turning actions into interactions is this hook's job.
  //
  // Only ever a named tier. A camp carries no name, so there is nothing to open a dialog for and its button founds outright.
  const [settlementDialogTier, setSettlementDialogTier] = useState<FoundableSettlementTier | null>(null);

  // Set while the player is being asked whether a new settlement may replace what stands on the tile. Null closes the dialog.
  const [replaceStructurePrompt, setReplaceStructurePrompt] = useState<ReplaceStructurePrompt | null>(null);

  // Every unit of the one force the split dialog is dividing, or null while it is closed.
  const [splitDialogUnits, setSplitDialogUnits] = useState<readonly ObservedForceTile[] | null>(null);

  // A flag rather than an id, because the dialog covers the whole selection, which the hook already has.
  const [manageResourcesDialogOpen, setManageResourcesDialogOpen] = useState(false);

  const [isMovementModePickerToggledOn, setIsMovementModePickerToggledOn] = useState(false);

  // The unnamed tiers found from here rather than through the dialog, so this hook runs the order for them.
  const settleMutation = useSettleForceMutation(gameId, playerId, {
    onSuccess: (result) => openToast(describeFounding(result), "success"),
    // The server's own wording, which is written to be read by the player: the ground cannot be settled, the force has no
    // movement left. There is no dialog to show it in, so it goes to the toast.
    onError: (error) =>
      openToast(error instanceof Error ? error.message : "The settlement could not be founded.", "danger"),
  });

  const { mutate: startBattle } = useInitiateBattleMutation(gameId, playerId, {
    onSuccess: () => openToast("Battle has begun!", "warning"),
    onError: (error) => openToast(error instanceof Error ? error.message : "The battle could not be started.", "danger"),
  });

  const { mutate: makeContact } = useMakeContactMutation(gameId, playerId, {
    onSuccess: (result) => onIntroduced(result.introducedPlayerIds),
    onError: (error) => openToast(error instanceof Error ? error.message : "Contact could not be made.", "danger"),
  });

  const [cancelActivityPrompt, setCancelActivityPrompt] = useState<CancelActivityPrompt | null>(null);

  /** Frees the force in the snapshots held here, which the map refetch does not reach. */
  const onActivityCancelled = useCallback(
    ({ unitInstanceId, campaignMovementRemaining, message }: CancelForceActivityResult) => {
      const release = (force: ObservedForceTile): ObservedForceTile =>
        force.id === unitInstanceId
          ? { ...force, building: null, campaignMovementRemaining, hasCampaignMovementRemaining: campaignMovementRemaining > 0 }
          : force;

      setSelectedForces((current) => current.map(release));
      setForceSelectionTile((current) => (current == null ? null : { ...current, forces: current.forces.map(release) }));
      setCancelActivityPrompt(null);
      openToast(message, "success");
    },
    [openToast],
  );

  const {
    mutate: cancelActivity,
    reset: resetCancelActivity,
    isPending: isCancellingActivity,
    error: cancelActivityFailure,
  } = useCancelForceActivityMutation(gameId, playerId, { onSuccess: onActivityCancelled });

  const cancelActivityError =
    cancelActivityFailure == null
      ? null
      : cancelActivityFailure instanceof Error
        ? cancelActivityFailure.message
        : "The activity could not be cancelled.";

  /** Closes the cancel-activity dialog, leaving the force at what it was doing. */
  const closeCancelActivityDialog = useCallback(() => {
    setCancelActivityPrompt(null);
    resetCancelActivity();
  }, [resetCancelActivity]);

  /** Cancels the activity the dialog is asking about. The dialog stays open on a refusal, to show why. */
  const confirmCancelActivity = useCallback(() => {
    if (cancelActivityPrompt != null) {
      cancelActivity(cancelActivityPrompt.forceId);
    }
  }, [cancelActivity, cancelActivityPrompt]);

  // Reset all force-selection state when the game closes. Adjusted during render, so nothing from the closed game paints again.
  const [seenGameId, setSeenGameId] = useState(gameId);
  if (gameId !== seenGameId) {
    setSeenGameId(gameId);
    if (gameId == null) {
      setSelectedForces([]);
      setVisibleForceIdsByTile({});
      setTileByForceId({});
      setForceSelectionTile(null);
      setSettlementDialogTier(null);
      setReplaceStructurePrompt(null);
      setSplitDialogUnits(null);
      setManageResourcesDialogOpen(false);
      setIsMovementModePickerToggledOn(false);
      setCancelActivityPrompt(null);
    }
  }

  /** Closes the create-settlement dialog. */
  const closeSettlementDialog = useCallback(() => setSettlementDialogTier(null), []);

  /** Closes the split dialog, discarding whatever division was composed in it. */
  const closeSplitDialog = useCallback(() => setSplitDialogUnits(null), []);

  /** Clears the selection once a force has been split, since the units held here describe it as it was. */
  const onForceSplit = useCallback(() => {
    setSelectedForces([]);
    setForceSelectionTile(null);
  }, []);

  /** Closes the Manage Cargo dialog, discarding the moves made in it. */
  const closeManageResourcesDialog = useCallback(() => setManageResourcesDialogOpen(false), []);

  // Memoised because both the bar and every map tile take it, and Tile is memoised — a fresh Set each render
  // would defeat that and re-render the whole grid on any unrelated state change.
  const selectedForceIds = useMemo<ReadonlySet<number>>(
    () => new Set(selectedForces.map((force) => force.id)),
    [selectedForces],
  );

  // How many Forces the selection is, with a Command counting as one. What a move is judged on.
  const selectedForceCount = useMemo(() => groupUnitsIntoForces(selectedForces).length, [selectedForces]);

  // The ids the actions query is keyed on. Sorted here so the identity is stable while the selection's contents
  // are, however the player reordered it by ctrl+clicking things off and on again.
  const selectedForceIdList = useMemo(
    () => [...selectedForceIds].sort((a, b) => a - b),
    [selectedForceIds],
  );

  // The tiles the selection stands on, as "x,y" keys, for the hover marker to leave alone — the tile toolbar already describes a tile the forces are on. A
  // set because a selection could in principle span tiles, even though the bar only ever offers one tile's forces.
  const selectedForceTileKeys = useMemo<ReadonlySet<string>>(() => {
    const keys = new Set<string>();

    for (const force of selectedForces) {
      const tile = tileByForceId[force.id];

      if (tile != null) {
        keys.add(getTileKey(tile.x, tile.y));
      }
    }

    return keys;
  }, [selectedForces, tileByForceId]);

  const getVisibleForceForTile = useCallback(
    (tile: TileCell, options?: { forces?: ObservedForceTile[] }) => {
      const units = options?.forces ?? tile.forces ?? [];
      if (units.length === 0) return null;

      const forces = groupUnitsIntoForces(units);

      const visibleForceId = visibleForceIdsByTile[getTileKey(tile.x, tile.y)];
      const pinnedUnit = units.find((unit) => unit.id === visibleForceId);

      if (pinnedUnit != null) {
        return forces.find((force) => isSameForce(force, pinnedUnit)) ?? null;
      }

      return getForceWithMaxHealthy(forces);
    },
    [visibleForceIdsByTile],
  );

  const getVisibleForceId = useCallback((tile: TileCell) => getVisibleForceForTile(tile)?.id, [getVisibleForceForTile]);

  /**
   * Picks a force from the selection bar.
   *
   * A plain click clears the selection and sets it to this force alone. A ctrl/⌘+click appends it, or removes it
   * again when it is already selected — including when it is the last one, which leaves nothing selected. That is
   * why the dock stays mounted while the bar has a tile to show (see GameUI): the player has to be able to click
   * again in the bar they just emptied.
   */
  const chooseForce = useCallback(
    (force: ObservedForceTile, append: boolean = false) => {
      const wasSelected = selectedForces.some((selected) => isSameForce(selected, force));

      // The bar reports the one unit clicked, so the rest of its Command comes from the tile.
      const units = (forceSelectionTile?.forces ?? [force]).filter((unit) => isSameForce(unit, force));

      if (!append) {
        setSelectedForces(units);
      } else if (wasSelected) {
        setSelectedForces((current) => current.filter((selected) => !isSameForce(selected, force)));
      } else {
        setSelectedForces((current) => [...current, ...units]);
      }

      if (forceSelectionTile == null) return;

      // Pinned only when the click *selected* the force. Pinning on a removing ctrl+click would leave the tile
      // drawing the very force the player just deselected.
      const isNowSelected = !append || !wasSelected;
      if (!isNowSelected) return;

      setVisibleForceIdsByTile((current) => ({
        ...current,
        [getTileKey(forceSelectionTile.x, forceSelectionTile.y)]: force.id,
      }));
    },
    [forceSelectionTile, selectedForces],
  );

  /** Names the selection for a toast, so a multi-force order reads as one rather than as a mystery. */
  const describeSelection = useCallback(() => {
    return selectedForces.map((force) => `#${force.id}`).join(", ");
  }, [selectedForces]);

  /**
   * Works out what holding a tile should do, given what is selected and where it stands.
   *
   * The caller decides what to say about each outcome and owns the request itself: this hook knows what is selected, not how
   * to talk to the API. Deliberately the same shape of decision the numpad makes, so both gestures obey one rule.
   */
  const getStepToTile = useCallback(
    (tile: TileCell): StepPlan => {
      if (selectedForces.length === 0) return { kind: "nothing-selected" };
      if (selectedForceCount > 1) return { kind: "multiple-selected" };

      // Any unit stands for its whole Command, which the server moves together.
      const force = selectedForces[0];
      const origin = tileByForceId[force.id];

      // No recorded origin means the force was never picked up from a tile we saw, which shouldn't happen — but guessing a
      // direction from nothing would move it somewhere arbitrary, so do nothing instead.
      if (origin == null) return { kind: "nothing-selected" };

      if (origin.x === tile.x && origin.y === tile.y) return { kind: "already-here" };

      const direction = directionBetween(origin, tile);
      if (direction == null) return { kind: "too-far" };

      return { kind: "step", unitInstanceId: force.id, direction };
    },
    [selectedForceCount, selectedForces, tileByForceId],
  );

  /**
   * Brings the selection up to date after a force has stepped to a new tile.
   *
   * Everything here is read from the step's own response rather than from cached state. The response describes the map as it
   * is *after* the move, including the destination tile and everything standing on it, so this needs no second read and
   * cannot act on a view of the map from before the force set off.
   */
  const onForceMoved = useCallback(
    (result: StepForceResponse) => {
      const { unitInstanceId, xCoord, yCoord, campaignMovementRemaining } = result;

      const destinationTile = result.tiles.find((tile) => tile.xCoord === xCoord && tile.yCoord === yCoord);
      const forcesOnDestination = destinationTile?.forces ?? [];

      setSelectedForces((current) => {
        const mover = current.find((force) => force.id === unitInstanceId);

        if (mover == null) return current;

        return current.map((force) => {
          if (!isSameForce(force, mover)) return force;

          // The server's own account of the unit after the step is preferred, being current in every field. It falls back to
          // patching movement only, for the case where refreshing the player's view of the map failed and the response carries
          // no tiles. The step itself still happened, so the bar must still show it was paid for.
          return (
            forcesOnDestination.find((moved) => moved.id === force.id) ?? {
              ...force,
              campaignMovementRemaining,
              hasCampaignMovementRemaining: campaignMovementRemaining > 0,
            }
          );
        });
      });

      // The tile pin follows the force to its destination so that tile draws it. The stale pin on the tile it left needs no
      // clearing: getVisibleForceForTile falls back to the strongest force present when the pinned id isn't there any more.
      setVisibleForceIdsByTile((current) => ({ ...current, [getTileKey(xCoord, yCoord)]: unitInstanceId }));

      // Recorded origins have to follow the force, or a second hold would be judged against where it used to stand. Every
      // owned force on the destination is recorded, not just the mover, so one picked from the bar can be moved straight on.
      setTileByForceId((current) => {
        const next = { ...current, [unitInstanceId]: { x: xCoord, y: yCoord } };
        for (const force of forcesOnDestination) {
          if (force.ownerPlayerId === playerId) {
            next[force.id] = { x: xCoord, y: yCoord };
          }
        }
        return next;
      });

      // The bar belongs to wherever the force now stands, not where it set off from — otherwise moving off a crowded tile
      // leaves the bar offering that tile's forces, including the one that just left it. Same rule as selecting a tile by
      // hand: shown whenever the player has any force there, even the mover alone. Null only when the response carried no
      // destination tile (the vision refresh failed), since the bar has nothing honest to describe then.
      const ownedOnDestination = forcesOnDestination.filter((force) => force.ownerPlayerId === playerId);
      setForceSelectionTile(ownedOnDestination.length > 0 ? { x: xCoord, y: yCoord, forces: ownedOnDestination } : null);
    },
    [playerId],
  );

  /**
   * Steps the selected force one tile, when there is exactly one selected.
   *
   * Returns the force to move, or null when the press should be ignored. The caller owns the request itself: this hook knows
   * what is selected, not how to talk to the API.
   */
  const getForceToStep = useCallback(() => {
    return selectedForceCount === 1 ? selectedForces[0] : null;
  }, [selectedForceCount, selectedForces]);

  // The backend decides which actions apply to the selection and whether each can be taken right now. With
  // several forces selected it judges every one of them: an action is enabled only when all of them can take it.
  const { data: forceContextActions } = useForceContextActionsQuery(selectedForceIdList);

  const closeMovementModePicker = useCallback(() => setIsMovementModePickerToggledOn(false), []);

  // A step can start a battle while the picker is open, and the forces can't change mode in one.
  const movementModePickerOpen =
    isMovementModePickerToggledOn && (forceContextActions ?? []).some((action) => action.actionType === "MovementMode" && action.isEnabled);

  /** Always opens the dialog: the one action covers taking, dropping and exchanging, so there is no case with nothing to decide. */
  const startTakeResources = useCallback((forceIds: readonly number[]) => {
    if (forceIds.length > 0) {
      setManageResourcesDialogOpen(true);
    }
  }, []);

  /** Founds a settlement, once nothing stands in its way: a named tier asks for its name first, an unnamed one is founded outright. */
  const startFounding = useCallback(
    (unitInstanceId: number, tier: FoundableSettlementTier) => {
      if (isNamedTier(tier)) {
        setSettlementDialogTier(tier);
        return;
      }

      settleMutation.mutate({ unitInstanceId, tier });
    },
    [settleMutation],
  );

  /** What founding this tier would do to the structures on the force's tile, read from the map and catalogue already cached. */
  const checkReplacement = useCallback(
    (unitInstanceId: number, tier: FoundableSettlementTier) => {
      const origin = tileByForceId[unitInstanceId];
      const tiles = queryClient.getQueryData<CampaignMapTilesResponse>(playerCampaignTilesKey(gameId, playerId))?.tiles;
      const standingOn = tiles?.find((tile) => tile.xCoord === origin?.x && tile.yCoord === origin?.y);
      const kindByCode = queryClient.getQueryData<StructureDisplayLookup>(structureDisplayInfoKey)?.kindByCode;

      return findReplacedStructure(standingOn?.structures ?? [], STRUCTURE_CODE_BY_TIER[tier], kindByCode);
    },
    [gameId, playerId, queryClient, tileByForceId],
  );

  /** Closes the replace-structure dialog, leaving what stands on the tile alone. */
  const closeReplaceStructureDialog = useCallback(() => setReplaceStructurePrompt(null), []);

  /** Carries on with the founding the replace-structure dialog interrupted. */
  const confirmReplaceStructure = useCallback(() => {
    if (replaceStructurePrompt != null) {
      setReplaceStructurePrompt(null);
      startFounding(replaceStructurePrompt.unitInstanceId, replaceStructurePrompt.tier);
    }
  }, [replaceStructurePrompt, startFounding]);

  /**
   * Starts the interaction behind a backend-driven action.
   *
   * The backend deliberately doesn't know what a button *does* — only whether it's allowed — so the mapping from
   * action type to interaction lives here. Whatever the interaction is, it acts on the whole selection.
   */
  const runForceAction = useCallback(
    ({ actionType, label, confirmationMessage }: ForceContextAction) => {
      if (selectedForces.length === 0) return;

      setIsMovementModePickerToggledOn((isOn) => actionType === "MovementMode" && !isOn);

      switch (actionType) {
        // Opens a dialog, which works in memory until the player confirms. It divides one force, so a selection of several is
        // turned away. A Command is one force.
        case "SplitForce": {
          if (selectedForceCount > 1) {
            openToast(`Select a single force to split — ${describeSelection()} is more than one.`, "info");
            break;
          }

          setSplitDialogUnits(selectedForces);
          break;
        }

        // One settler, one settlement: a selection of several is turned away rather than pooled, because a settlement takes
        // one name and one population and a second force has nowhere to go.
        //
        // Either tier asks first when it would replace a structure already on the tile, since the loss is permanent.
        case "CreateVillage":
        case "EstablishCamp": {
          if (selectedForces.length > 1) {
            openToast(`Select a single force to found a settlement — ${describeSelection()} is more than one.`, "info");
            break;
          }

          const tier: FoundableSettlementTier = actionType === "CreateVillage" ? "Village" : "Camp";

          const unitInstanceId = selectedForces[0].id;
          const replacement = checkReplacement(unitInstanceId, tier);

          if (replacement.kind === "unknown") {
            openToast("Could not check what this would replace. Try again in a moment.", "info");
            break;
          }

          if (replacement.kind === "replaces") {
            setReplaceStructurePrompt({ unitInstanceId, tier, current: replacement.current, proposed: replacement.proposed });
            break;
          }

          startFounding(unitInstanceId, tier);
          break;
        }

        case "Battle": {
          // The API only offers this when every selected force is in battle, and one map shows one battle.
          const unitId = selectedForces[0].id;
          const battleTile = tileByForceId[unitId];

          if (battleTile != null) {
            onOpenBattle({ x: battleTile.x, y: battleTile.y, unitId });
          }
          break;
        }

        case "InitiateBattle":
          startBattle(selectedForceIdList);
          break;

        case "MakeContact":
          makeContact({ unitInstanceIds: selectedForceIdList, onlyOnSharedTile: false });
          break;

        // No single-force guard: the dialog plans the whole selection at once, since what one force
        // picks up is what another cannot, and goods move between them.
        case "TakeResources":
          startTakeResources(selectedForceIdList);
          break;

        // One force at a time, because the confirmation describes what that force will lose.
        case "CancelActivity": {
          if (selectedForces.length > 1) {
            openToast(`Select a single force to cancel what it is doing — ${describeSelection()} is more than one.`, "info");
            break;
          }

          setCancelActivityPrompt({
            forceId: selectedForces[0].id,
            label: getForceActionLabel(actionType, label),
            message: confirmationMessage ?? "Any progress will be lost.",
          });
          break;
        }
      }
    },
    [checkReplacement, describeSelection, makeContact, onOpenBattle, openToast, selectedForceCount, selectedForceIdList, selectedForces, startBattle, startFounding, startTakeResources, tileByForceId],
  );

  /**
   * Selects the player's force on a clicked tile, and offers every owned force there in the selection bar.
   *
   * `preferredForceId` picks that force rather than the one the tile is drawing, for a caller that already knows which it wants. Ignored when the force is not
   * on the tile, which then selects as a plain click would.
   */
  const selectForceFromTile = useCallback(
    (t: TileCell, preferredForceId?: number) => {
      if (playerId == null) return;

      // Only the player's own forces are ever selectable, so an enemy or ally sharing the tile is drawn on the
      // map but never offered in the bar. This filter is what makes that true — the bar shows what it's given.
      const ownedForces = (t.forces ?? []).filter((force) => force.ownerPlayerId === playerId);

      // Record where these forces stand. This is the only place the map tells us a force's position, and holding a tile
      // later needs it to work out which direction that tile lies in. Recorded for every owned force on the tile, not just
      // the one selected, so ctrl+clicking a different one in the bar finds an origin already waiting.
      if (ownedForces.length > 0) {
        setTileByForceId((current) => {
          const next = { ...current };
          for (const force of ownedForces) {
            next[force.id] = { x: t.x, y: t.y };
          }
          return next;
        });
      }

      // Clicking the map always replaces the selection, however many forces were in it. Multi-select is the bar's
      // gesture; the map's click is what starts a fresh selection.
      if (ownedForces.length > 0) {
        // The force the tile is already drawing (or the strongest, when nothing is pinned). With a lone force that is
        // simply that force, so one branch covers both the single- and multi-force tile.
        const displayedOwnedForce =
          ownedForces.find((force) => force.id === preferredForceId) ?? getVisibleForceForTile(t, { forces: ownedForces }) ?? ownedForces[0];

        setSelectedForces(ownedForces.filter((force) => isSameForce(force, displayedOwnedForce)));
        setVisibleForceIdsByTile((current) => ({
          ...current,
          [getTileKey(t.x, t.y)]: displayedOwnedForce.id,
        }));

        // Offered even for a single force: the bar is where its strength and remaining movement are shown.
        setForceSelectionTile({ x: t.x, y: t.y, forces: ownedForces });
      } else {
        setSelectedForces([]);
        setForceSelectionTile(null);
      }
    },
    [playerId, getVisibleForceForTile],
  );

  const contextActionToolbarActions = useMemo<ContextActionToolbarAction[]>(() => {
    if (selectedForces.length === 0) return [];

    // Every action comes from the backend now, including the ones it has judged unavailable — those render greyed
    // out with their reasons, rather than being filtered away, so the player learns why. Choosing between forces
    // on a tile used to be a frontend-only button here; it is the selection bar's job instead.
    return (forceContextActions ?? []).map((action) => ({
      key: action.actionType,
      label: getForceActionLabel(action.actionType, action.label),
      icon: getForceActionIcon(action.actionType),
      displayOrder: action.displayOrder,
      isEnabled: action.isEnabled,
      disabledReasons: action.disabledReasons,
      onClick: () => runForceAction(action),
    }));
  }, [runForceAction, selectedForces, forceContextActions]);

  return {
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
  };
}
