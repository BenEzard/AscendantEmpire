import type { ReactNode } from "react";
import { act, renderHook, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import type { CampaignMapTilesResponse } from "@/features/map/api/playerCampaignMapApi";
import type { StructureDisplayInfoDto } from "@/features/map/api/structureDisplayApi";
import type { ObservedForceTile, TileCell } from "@/features/map/components/TileTypes";
import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { structureDisplayInfoKey, type StructureDisplayLookup } from "@/features/map/hooks/useStructureDisplayInfo";
import type { ToastVariant } from "@/hooks/useToast";
import { getForceContextActions } from "../../api/forceContextActionsApi";
import type { StepForceResponse } from "../../api/forceMovementApi";
import type { OpenBattleMap } from "../useBattleMapView";
import { useForceSelection } from "../useForceSelection";

// The hook queries the backend for the selection's context actions. Those are the toolbar's business, not
// this file's, so the request is stubbed away rather than served.
vi.mock("../../api/forceContextActionsApi", () => ({
  getForceContextActions: vi.fn(async () => []),
}));

// An unnamed tier founds without a dialog, so the hook itself posts the order. isNamedTier is kept real: which tiers carry a
// name is the rule under test here, not something the test should get to decide.
const settleForce = vi.hoisted(() => vi.fn());

vi.mock("../../api/settleForceApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("../../api/settleForceApi")>()),
  settleForce,
}));

const cancelForceActivity = vi.hoisted(() => vi.fn());

vi.mock("../../api/cancelForceActivityApi", () => ({ cancelForceActivity }));

const initiateBattle = vi.hoisted(() => vi.fn());

vi.mock("../../api/initiateBattleApi", () => ({ initiateBattle }));

const makeContact = vi.hoisted(() => vi.fn());

vi.mock("@/features/diplomacy/api/makeContactApi", () => ({ makeContact }));

const THIS_PLAYER_ID = 1;
const OTHER_PLAYER_ID = 2;

function wrapper({ children }: { children: ReactNode }) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>;
}

/** Builds a force, owned by the acting player unless told otherwise. */
function force(overrides: Partial<ObservedForceTile> = {}): ObservedForceTile {
  return {
    id: 1,
    recordType: 1,
    commandId: 100 + (overrides.id ?? 1),
    forceName: "Settler",
    ownerPlayerId: THIS_PLAYER_ID,
    unitTemplateId: 1,
    healthyTroops: 50,
    injuredTroops: 0,
    initialStrength: 50,
    hasCampaignMovementRemaining: true,
    campaignMovementRemaining: 2,
    campaignMovementPoints: 2,
    building: null,
    ...overrides,
  };
}

function tile(forces: ObservedForceTile[]): TileCell {
  // Biome and Geography arrive as their enum member names, not numbers — see BiomeType in @/types/map/Biome.
  return { x: 3, y: 4, biomeTypeId: "Coastal", geographyTypeId: "Flat", isExplored: true, forces };
}

/**
 * Builds what the step endpoint answers with: where the force ended up, and the player's refreshed view of the map.
 *
 * `forcesOnDestination` is everything standing on the destination tile *after* the move — the mover included — which is what
 * the hook reads to re-point the selection bar.
 */
function stepResult({
  unitInstanceId = 1,
  x,
  y,
  campaignMovementRemaining = 1,
  forcesOnDestination,
}: {
  unitInstanceId?: number;
  x: number;
  y: number;
  campaignMovementRemaining?: number;
  forcesOnDestination?: ObservedForceTile[];
}): StepForceResponse {
  return {
    unitInstanceId,
    xCoord: x,
    yCoord: y,
    campaignMovementRemaining,
    campaignMovementPoints: 2,
    stepCost: 1,
    riverMovementCost: 0,
    startedBattle: false,
    riverCrossed: "None",
    riverAlong: "None",
    tiles:
      forcesOnDestination == null
        ? []
        : [
            {
              xCoord: x,
              yCoord: y,
              biomeTypeId: "Coastal",
              campaignMapGeographyTypeId: "Flat",
              isExplored: true,
              structures: [],
              forces: forcesOnDestination as CampaignMapTilesResponse["tiles"][number]["forces"],
            },
          ],
    observers: [],
  };
}

function renderForceSelection(
  openToast: (message: string, variant?: ToastVariant) => void = vi.fn(),
  queryClient?: QueryClient,
  onIntroduced: (playerIds: readonly number[]) => void = vi.fn(),
  onOpenBattle: (battle: OpenBattleMap) => void = vi.fn(),
) {
  return renderHook(() => useForceSelection({ gameId: 1, playerId: THIS_PLAYER_ID, openToast, onIntroduced, onOpenBattle }), {
    wrapper:
      queryClient == null
        ? wrapper
        : ({ children }: { children: ReactNode }) => <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>,
  });
}

const watchTowerKind: StructureDisplayInfoDto = {
  structureId: 2,
  code: "wooden-watch-tower",
  name: "Wooden Watch Tower",
  mapImagePath: "",
  slots: ["Primary"],
};

const structureKinds: StructureDisplayInfoDto[] = [
  { structureId: 1, code: "village", name: "Village", mapImagePath: "", slots: ["Primary"] },
  watchTowerKind,
  { structureId: 3, code: "palisade", name: "Palisade", mapImagePath: "", slots: ["Secondary"] },
  { structureId: 4, code: "camp", name: "Camp", mapImagePath: "", slots: ["Primary"] },
];

/** A cache holding the map with one structure on the tile the tests select, and the structure catalogue unless told it has not loaded. */
function cacheWithStructure(structureCode: string, isCatalogueLoaded = true): QueryClient {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });

  const tiles: CampaignMapTilesResponse = {
    tiles: [
      {
        xCoord: 3,
        yCoord: 4,
        biomeTypeId: "Coastal",
        campaignMapGeographyTypeId: "Flat",
        isExplored: true,
        structures: [
          { id: 50, ownerPlayerId: THIS_PLAYER_ID, structureId: 2, structureCode, settlementName: null, settlementTier: null, settlementId: null, positionOnTile: 0, completionPercent: 100 },
        ],
        forces: [],
      },
    ],
  };

  queryClient.setQueryData(playerCampaignTilesKey(1, THIS_PLAYER_ID), tiles);

  if (isCatalogueLoaded) {
    const lookup: StructureDisplayLookup = {
      nameByStructureId: new Map(),
      codeByStructureId: new Map(),
      kindByCode: new Map(structureKinds.map((structureKind) => [structureKind.code, structureKind])),
    };

    queryClient.setQueryData(structureDisplayInfoKey, lookup);
  }

  return queryClient;
}

/** The selection as ids, in selection order — what nearly every assertion below is about. */
function selectedIds(result: { current: ReturnType<typeof useForceSelection> }): number[] {
  return result.current.selectedForces.map((f) => f.id);
}

describe("useForceSelection", () => {
  /**
   * The bar shows whatever it's given, so ownership has to be filtered before it gets there. An enemy or ally
   * sharing the tile is still drawn on the map — it just isn't something this player can select.
   */
  it("offers only the acting player's own forces when a tile holds several players' forces", () => {
    const { result } = renderForceSelection();

    act(() => {
      result.current.selectForceFromTile(
        tile([
          force({ id: 1 }),
          force({ id: 2, ownerPlayerId: OTHER_PLAYER_ID }),
          force({ id: 3 }),
          force({ id: 4, ownerPlayerId: OTHER_PLAYER_ID }),
        ]),
      );
    });

    expect(result.current.forceSelectionTile?.forces.map((f) => f.id)).toEqual([1, 3]);
  });

  /**
   * A lone force still gets the bar — it is where the force's strength and remaining movement are shown — and an enemy
   * sharing the tile doesn't count towards it.
   */
  it("offers the bar for a single owned force, leaving out an enemy sharing the tile", () => {
    const { result } = renderForceSelection();

    act(() => {
      result.current.selectForceFromTile(tile([force({ id: 1 }), force({ id: 2, ownerPlayerId: OTHER_PLAYER_ID })]));
    });

    expect(result.current.forceSelectionTile?.forces.map((f) => f.id)).toEqual([1]);
    expect(selectedIds(result)).toEqual([1]);
  });

  it("selects nothing on a tile holding only another player's forces", () => {
    const { result } = renderForceSelection();

    act(() => {
      result.current.selectForceFromTile(tile([force({ id: 1, ownerPlayerId: OTHER_PLAYER_ID })]));
    });

    expect(result.current.selectedForces).toEqual([]);
    expect(result.current.forceSelectionTile).toBeNull();
  });

  it("selects the strongest owned force by default on a multi-force tile", () => {
    const { result } = renderForceSelection();

    act(() => {
      result.current.selectForceFromTile(
        tile([force({ id: 1, healthyTroops: 10 }), force({ id: 2, healthyTroops: 90 })]),
      );
    });

    expect(selectedIds(result)).toEqual([2]);
  });

  it("selects the preferred force over the strongest, and still offers the whole tile in the bar", () => {
    const { result } = renderForceSelection();

    act(() => {
      result.current.selectForceFromTile(tile([force({ id: 1, healthyTroops: 10 }), force({ id: 2, healthyTroops: 90 })]), 1);
    });

    expect(selectedIds(result)).toEqual([1]);
    expect(result.current.forceSelectionTile?.forces.map((f) => f.id)).toEqual([1, 2]);
  });

  it("falls back to the strongest force when the preferred one is no longer on the tile", () => {
    const { result } = renderForceSelection();

    act(() => {
      result.current.selectForceFromTile(tile([force({ id: 1, healthyTroops: 10 }), force({ id: 2, healthyTroops: 90 })]), 99);
    });

    expect(selectedIds(result)).toEqual([2]);
  });

  it("changes the selection when a force is chosen from the bar", () => {
    const { result } = renderForceSelection();
    const weakerForce = force({ id: 1, healthyTroops: 10 });

    act(() => {
      result.current.selectForceFromTile(tile([weakerForce, force({ id: 2, healthyTroops: 90 })]));
    });
    act(() => {
      result.current.chooseForce(weakerForce);
    });

    expect(selectedIds(result)).toEqual([1]);
    // Choosing also decides which force is drawn on that tile, so the map agrees with the bar.
    expect(result.current.getVisibleForceId(tile([weakerForce, force({ id: 2, healthyTroops: 90 })]))).toBe(1);
  });

  /**
   * The agreed multi-select behaviour, walked gesture by gesture. It is kept as one sequence rather than split
   * into a test per row because the rules are about *transitions* — "a plain click clears first" and "ctrl+click
   * removes what is already selected" only mean anything against the state the previous gesture left behind.
   */
  it("appends on ctrl+click, removes an already-selected force, and replaces the lot on a plain click", () => {
    const { result } = renderForceSelection();

    const forceA = force({ id: 1 });
    const forceB = force({ id: 2 });
    const forceC = force({ id: 3 });

    act(() => {
      result.current.selectForceFromTile(tile([forceA, forceB, forceC]));
    });

    // Left click A: A is selected.
    act(() => result.current.chooseForce(forceA, false));
    expect(selectedIds(result)).toEqual([1]);

    // Left click B: B is selected (A dropped).
    act(() => result.current.chooseForce(forceB, false));
    expect(selectedIds(result)).toEqual([2]);

    // Ctrl+click B: B was selected, so it comes out — leaving nothing.
    act(() => result.current.chooseForce(forceB, true));
    expect(selectedIds(result)).toEqual([]);

    // Left click A: A is selected.
    act(() => result.current.chooseForce(forceA, false));
    expect(selectedIds(result)).toEqual([1]);

    // Ctrl+click B: A and B.
    act(() => result.current.chooseForce(forceB, true));
    expect(selectedIds(result)).toEqual([1, 2]);

    // Ctrl+click C: A, B and C.
    act(() => result.current.chooseForce(forceC, true));
    expect(selectedIds(result)).toEqual([1, 2, 3]);

    // Ctrl+click B: B was selected, so it comes out of the middle — A and C.
    act(() => result.current.chooseForce(forceB, true));
    expect(selectedIds(result)).toEqual([1, 3]);

    // Left click B: a plain click always clears first, so only B survives.
    act(() => result.current.chooseForce(forceB, false));
    expect(selectedIds(result)).toEqual([2]);
  });

  /**
   * Deselecting the last force is allowed, and is why the dock stays mounted on a tile with a bar: if it
   * unmounted here, the bar would vanish out from under the cursor that was clicking in it.
   */
  it("empties the selection when the only selected force is ctrl+clicked", () => {
    const { result } = renderForceSelection();
    const onlyForce = force({ id: 1 });

    act(() => {
      result.current.selectForceFromTile(tile([onlyForce, force({ id: 2 })]));
    });
    act(() => result.current.chooseForce(onlyForce, false));
    act(() => result.current.chooseForce(onlyForce, true));

    expect(result.current.selectedForces).toEqual([]);
    expect(result.current.selectedForceIds.size).toBe(0);
    // The bar still has a tile to render, so the dock has a reason to stay on screen.
    expect(result.current.forceSelectionTile).not.toBeNull();
  });

  /**
   * The tile draws the force the player last *selected*. Pinning on a removing ctrl+click would leave the map
   * showing the one force the player has just taken out of the selection.
   */
  it("leaves the tile's drawn force alone when a ctrl+click removes a force", () => {
    const { result } = renderForceSelection();

    const forceA = force({ id: 1, healthyTroops: 10 });
    const forceB = force({ id: 2, healthyTroops: 90 });
    const tileCell = tile([forceA, forceB]);

    act(() => {
      result.current.selectForceFromTile(tileCell);
    });
    act(() => result.current.chooseForce(forceA, false));

    expect(result.current.getVisibleForceId(tileCell)).toBe(1);

    // Add B (which pins B), then take B straight back out again.
    act(() => result.current.chooseForce(forceB, true));
    expect(result.current.getVisibleForceId(tileCell)).toBe(2);

    act(() => result.current.chooseForce(forceB, true));

    expect(selectedIds(result)).toEqual([1]);
    expect(result.current.getVisibleForceId(tileCell)).toBe(2);
  });

  /** Clicking the map is how a fresh selection starts, so it replaces a multi-force selection rather than adding to it. */
  it("resets to a single force when a tile is clicked with several forces selected", () => {
    const { result } = renderForceSelection();

    const forceA = force({ id: 1 });
    const forceB = force({ id: 2 });

    act(() => {
      result.current.selectForceFromTile(tile([forceA, forceB]));
    });
    act(() => result.current.chooseForce(forceA, false));
    act(() => result.current.chooseForce(forceB, true));

    expect(selectedIds(result)).toEqual([1, 2]);

    act(() => {
      result.current.selectForceFromTile({ ...tile([force({ id: 7 })]), x: 9, y: 9 });
    });

    expect(selectedIds(result)).toEqual([7]);
  });

  /**
   * The id set is handed to every memoised Tile. A fresh Set on each render would defeat that memo and re-render
   * the whole grid whenever anything else in the page changed.
   */
  it("keeps the selected id set identity stable while the selection is unchanged", () => {
    const { result, rerender } = renderForceSelection();

    act(() => {
      result.current.selectForceFromTile(tile([force({ id: 1 }), force({ id: 2 })]));
    });

    const firstSet = result.current.selectedForceIds;
    rerender();

    expect(result.current.selectedForceIds).toBe(firstSet);
  });

  /**
   * Holding a tile orders the selected force onto it. The hook decides what the gesture *means* — the caller owns
   * the request and the messaging — so these pin the verdict rather than any API call.
   */
  describe("getStepToTile", () => {
    /** Puts a force on a tile at the given coordinate and selects it, returning the rendered hook. */
    function selectForceAt(x: number, y: number, forceId = 1) {
      const view = renderForceSelection();

      act(() => {
        view.result.current.selectForceFromTile({ ...tile([force({ id: forceId })]), x, y });
      });

      return view;
    }

    it("steps to a neighbouring tile, working out the direction from where the force stands", () => {
      const { result } = selectForceAt(5, 4);

      expect(result.current.getStepToTile({ ...tile([]), x: 6, y: 3 })).toEqual({
        kind: "step",
        unitInstanceId: 1,
        direction: "NorthEast",
      });
    });

    it("refuses a tile further than one step away", () => {
      const { result } = selectForceAt(5, 4);

      expect(result.current.getStepToTile({ ...tile([]), x: 9, y: 4 }).kind).toBe("too-far");
    });

    it("treats holding the tile the force already stands on as no move at all", () => {
      const { result } = selectForceAt(5, 4);

      expect(result.current.getStepToTile({ ...tile([]), x: 5, y: 4 }).kind).toBe("already-here");
    });

    it("does nothing when nothing is selected", () => {
      const { result } = renderForceSelection();

      expect(result.current.getStepToTile({ ...tile([]), x: 5, y: 4 }).kind).toBe("nothing-selected");
    });

    it("refuses to move an arbitrary one of several selected forces", () => {
      const { result } = renderForceSelection();
      const other = force({ id: 2 });

      act(() => result.current.selectForceFromTile({ ...tile([force({ id: 1 }), other]), x: 5, y: 4 }));
      act(() => result.current.chooseForce(other, true));

      expect(result.current.getStepToTile({ ...tile([]), x: 6, y: 4 }).kind).toBe("multiple-selected");
    });

    /**
     * The recorded origin has to follow the force, or the second hold of a two-tile walk would be judged against
     * where it set off from and come out one tile short.
     */
    it("judges the next hold against where the force moved to, not where it started", () => {
      const { result } = selectForceAt(5, 4);

      act(() => {
        result.current.onForceMoved(stepResult({ x: 6, y: 4, forcesOnDestination: [force({ id: 1 })] }));
      });

      expect(result.current.getStepToTile({ ...tile([]), x: 7, y: 4 })).toEqual({
        kind: "step",
        unitInstanceId: 1,
        direction: "East",
      });

      // And the tile it set off from is now two steps away, so it is out of reach rather than still adjacent.
      expect(result.current.getStepToTile({ ...tile([]), x: 4, y: 4 }).kind).toBe("too-far");
    });

    /**
     * The bar's forces are all on one tile, so picking a different one there has to find an origin already
     * recorded — selecting from the map stores every owned force on the tile, not just the one it selects.
     */
    it("can step a force chosen from the selection bar rather than the map", () => {
      const { result } = renderForceSelection();

      act(() => {
        result.current.selectForceFromTile({ ...tile([force({ id: 1 }), force({ id: 2 })]), x: 5, y: 4 });
      });

      act(() => {
        result.current.chooseForce(force({ id: 2 }));
      });

      expect(result.current.getStepToTile({ ...tile([]), x: 5, y: 5 })).toEqual({
        kind: "step",
        unitInstanceId: 2,
        direction: "South",
      });
    });
  });

  /**
   * The bar describes one tile's forces. When the selected force leaves that tile the bar has to follow it, or it goes on
   * offering the tile it set off from — including the force that is no longer standing there.
   */
  describe("the selection bar after a move", () => {
    /** Selects one of three forces sharing a tile, which is the case the bar exists for. */
    function selectFromCrowdedTile() {
      const view = renderForceSelection();

      act(() => {
        view.result.current.selectForceFromTile({
          ...tile([force({ id: 1 }), force({ id: 2 }), force({ id: 3 })]),
          x: 5,
          y: 4,
        });
      });

      return view;
    }

    it("re-points the bar at the destination tile when the force arrives among others", () => {
      const { result } = selectFromCrowdedTile();

      expect(result.current.forceSelectionTile).toMatchObject({ x: 5, y: 4 });

      act(() => {
        result.current.onForceMoved(
          stepResult({ x: 6, y: 4, forcesOnDestination: [force({ id: 1 }), force({ id: 8 })] }),
        );
      });

      expect(result.current.forceSelectionTile).toMatchObject({ x: 6, y: 4 });
      expect(result.current.forceSelectionTile?.forces.map((f) => f.id)).toEqual([1, 8]);
    });

    it("keeps the bar, showing only the mover, when the force moves somewhere it stands alone", () => {
      const { result } = selectFromCrowdedTile();

      act(() => {
        result.current.onForceMoved(stepResult({ x: 6, y: 4, forcesOnDestination: [force({ id: 1 })] }));
      });

      // A lone force still gets the bar, which is the same rule that governs selecting a tile by hand.
      expect(result.current.forceSelectionTile).toMatchObject({ x: 6, y: 4 });
      expect(result.current.forceSelectionTile?.forces.map((f) => f.id)).toEqual([1]);
    });

    it("leaves the moved force selected so it can be moved again straight away", () => {
      const { result } = selectFromCrowdedTile();

      act(() => {
        result.current.onForceMoved(
          stepResult({ x: 6, y: 4, forcesOnDestination: [force({ id: 1 }), force({ id: 8 })] }),
        );
      });

      expect(selectedIds(result)).toEqual([1]);
    });

    it("offers only the player's own forces on the destination, never an enemy sharing it", () => {
      const { result } = selectFromCrowdedTile();

      act(() => {
        result.current.onForceMoved(
          stepResult({
            x: 6,
            y: 4,
            forcesOnDestination: [force({ id: 1 }), force({ id: 8 }), force({ id: 9, ownerPlayerId: OTHER_PLAYER_ID })],
          }),
        );
      });

      expect(result.current.forceSelectionTile?.forces.map((f) => f.id)).toEqual([1, 8]);
    });

    it("takes the moved force's fresh state from the response rather than patching the snapshot it held", () => {
      const { result } = selectFromCrowdedTile();

      act(() => {
        result.current.onForceMoved(
          stepResult({
            x: 6,
            y: 4,
            forcesOnDestination: [force({ id: 1, campaignMovementRemaining: 0.5, healthyTroops: 44 })],
          }),
        );
      });

      const moved = result.current.selectedForces[0];
      expect(moved.campaignMovementRemaining).toBe(0.5);
      // Troop count too, not just movement: every field should be current, not only the one we knew had changed.
      expect(moved.healthyTroops).toBe(44);
    });

    it("still records the movement spent when refreshing the map view returned nothing", () => {
      const { result } = selectFromCrowdedTile();

      // The step committed but the vision refresh failed, so the response carries no tiles at all.
      act(() => {
        result.current.onForceMoved(stepResult({ x: 6, y: 4, campaignMovementRemaining: 0.5 }));
      });

      expect(result.current.selectedForces[0].campaignMovementRemaining).toBe(0.5);
      // The bar cannot describe the destination without data for it, and a bar for the tile the force left would be
      // worse than none at all.
      expect(result.current.forceSelectionTile).toBeNull();
    });

    it("lets a force picked up on the destination tile be moved without reselecting it from the map", () => {
      const { result } = selectFromCrowdedTile();

      act(() => {
        result.current.onForceMoved(
          stepResult({ x: 6, y: 4, forcesOnDestination: [force({ id: 1 }), force({ id: 8 })] }),
        );
      });

      act(() => {
        result.current.chooseForce(force({ id: 8 }));
      });

      expect(result.current.getStepToTile({ ...tile([]), x: 7, y: 4 })).toEqual({
        kind: "step",
        unitInstanceId: 8,
        direction: "East",
      });
    });
  });

  /**
   * The Battle button is backend-driven like every other action; what the hook owns is turning a press into the right battle map opening.
   */
  describe("the Battle action", () => {
    it("opens the battle map for the selected force, on the tile it stands on", async () => {
      // Only this test's selection is in battle, so the backend offers the Battle action for it.
      vi.mocked(getForceContextActions).mockResolvedValueOnce([
        { actionType: "Battle", label: "Battle", displayOrder: 1300, isEnabled: true, disabledReasons: [] },
      ]);

      const onOpenBattle = vi.fn();
      const { result } = renderForceSelection(undefined, undefined, undefined, onOpenBattle);

      act(() => {
        result.current.selectForceFromTile(tile([force({ id: 7 })]));
      });

      // The actions arrive asynchronously from the (mocked) query.
      await waitFor(() => expect(result.current.contextActionToolbarActions.map((action) => action.key)).toEqual(["Battle"]));

      act(() => result.current.contextActionToolbarActions[0].onClick());

      expect(onOpenBattle).toHaveBeenCalledExactlyOnceWith({ x: 3, y: 4, unitId: 7 });
    });
  });

  /**
   * The two settlement actions part company over whether the player names what they are founding. A village is named, so its
   * button can only open a dialog and ask; a camp is not, so its button has nothing to ask for and founds outright.
   */
  describe("the settlement actions", () => {
    beforeEach(() => {
      settleForce.mockReset();
    });

    /** Selects one force whose only available action is the one given, and returns the hook. */
    async function withSettlementAction(
      actionType: "CreateVillage" | "EstablishCamp",
      label: string,
      openToast = vi.fn(),
      queryClient?: QueryClient,
    ) {
      vi.mocked(getForceContextActions).mockResolvedValueOnce([
        { actionType, label, displayOrder: 1100, isEnabled: true, disabledReasons: [] },
      ]);

      const { result } = renderForceSelection(openToast, queryClient);

      act(() => {
        result.current.selectForceFromTile(tile([force({ id: 7 })]));
      });

      await waitFor(() =>
        expect(result.current.contextActionToolbarActions.map((action) => action.key)).toEqual([actionType]),
      );

      return result;
    }

    it("asks before a village replaces a structure, then goes on to name it", async () => {
      const result = await withSettlementAction("CreateVillage", "Create Village", vi.fn(), cacheWithStructure("wooden-watch-tower"));

      act(() => result.current.contextActionToolbarActions[0].onClick());

      expect(result.current.replaceStructurePrompt).toMatchObject({ current: watchTowerKind, proposed: { code: "village" } });
      expect(result.current.settlementDialogTier).toBeNull();

      act(() => result.current.confirmReplaceStructure());

      expect(result.current.replaceStructurePrompt).toBeNull();
      expect(result.current.settlementDialogTier).toBe("Village");
    });

    /** A camp has no dialog of its own, so this prompt is the only thing between the button and the loss. */
    it("asks before a camp replaces a structure, and founds it only once confirmed", async () => {
      settleForce.mockRejectedValue(new Error("Not under test."));

      const result = await withSettlementAction("EstablishCamp", "Establish Camp", vi.fn(), cacheWithStructure("wooden-watch-tower"));

      await act(async () => result.current.contextActionToolbarActions[0].onClick());

      expect(result.current.replaceStructurePrompt).toMatchObject({ current: watchTowerKind, proposed: { code: "camp" } });
      expect(settleForce).not.toHaveBeenCalled();

      await act(async () => result.current.confirmReplaceStructure());

      await waitFor(() => expect(settleForce).toHaveBeenCalledWith({ unitInstanceId: 7, tier: "Camp" }));
    });

    it.each([
      ["CreateVillage", "Create Village"],
      ["EstablishCamp", "Establish Camp"],
    ] as const)("founds nothing when the player declines the replacement (%s)", async (actionType, label) => {
      const result = await withSettlementAction(actionType, label, vi.fn(), cacheWithStructure("wooden-watch-tower"));

      await act(async () => result.current.contextActionToolbarActions[0].onClick());
      await act(async () => result.current.closeReplaceStructureDialog());

      expect(result.current.replaceStructurePrompt).toBeNull();
      expect(result.current.settlementDialogTier).toBeNull();
      expect(settleForce).not.toHaveBeenCalled();
    });

    it("does not ask about a structure in another slot, which the settlement leaves standing", async () => {
      const result = await withSettlementAction("CreateVillage", "Create Village", vi.fn(), cacheWithStructure("palisade"));

      act(() => result.current.contextActionToolbarActions[0].onClick());

      expect(result.current.replaceStructurePrompt).toBeNull();
      expect(result.current.settlementDialogTier).toBe("Village");
    });

    /** Going ahead would skip the warning, which is the one thing it must not do. */
    it("founds nothing while it cannot tell what would be replaced, and says so", async () => {
      const openToast = vi.fn();
      const result = await withSettlementAction("EstablishCamp", "Establish Camp", openToast, cacheWithStructure("wooden-watch-tower", false));

      await act(async () => result.current.contextActionToolbarActions[0].onClick());

      expect(settleForce).not.toHaveBeenCalled();
      expect(openToast).toHaveBeenCalledWith(expect.stringContaining("Could not check"), "info");
    });

    it("opens the settlement dialog at the Village tier, and closes it again", async () => {
      const result = await withSettlementAction("CreateVillage", "Create Village");

      expect(result.current.settlementDialogTier).toBeNull();

      act(() => result.current.contextActionToolbarActions[0].onClick());

      expect(result.current.settlementDialogTier).toBe("Village");

      act(() => result.current.closeSettlementDialog());

      expect(result.current.settlementDialogTier).toBeNull();
    });

    /** A camp is a place the settlers stopped rather than one they founded, so there is no name to collect and no dialog. */
    it("founds a camp outright, with no name and no dialog", async () => {
      settleForce.mockResolvedValue({
        settlementId: 7,
        structureInstanceId: 91,
        name: null,
        tier: "Camp",
        settlerCount: 100,
        xCoord: 4,
        yCoord: 1,
        completionPercent: 0,
        turnsToComplete: 1,
      });

      const openToast = vi.fn();
      const result = await withSettlementAction("EstablishCamp", "Establish Camp", openToast);

      await act(async () => result.current.contextActionToolbarActions[0].onClick());

      await waitFor(() => expect(settleForce).toHaveBeenCalledWith({ unitInstanceId: 7, tier: "Camp" }));

      expect(result.current.settlementDialogTier).toBeNull();
      await waitFor(() => expect(openToast).toHaveBeenCalledWith(expect.stringContaining("Your camp founded"), "success"));
    });

    /** There is no dialog to show a camp's refusal in, so the server's own wording goes to the toast instead. */
    it("reports a refused camp in a toast", async () => {
      settleForce.mockRejectedValue(new Error("This ground cannot be settled."));

      const openToast = vi.fn();
      const result = await withSettlementAction("EstablishCamp", "Establish Camp", openToast);

      await act(async () => result.current.contextActionToolbarActions[0].onClick());

      await waitFor(() => expect(openToast).toHaveBeenCalledWith("This ground cannot be settled.", "danger"));
    });

    /**
     * A settlement takes one name and one population, and there is nowhere to put a second of either — so a selection of
     * several settlers is turned away rather than pooled into one settlement or founded from an arbitrary member of it.
     */
    it("refuses to open for a selection of several forces, and says why", async () => {
      vi.mocked(getForceContextActions).mockResolvedValue([
        { actionType: "CreateVillage", label: "Create Village", displayOrder: 1100, isEnabled: true, disabledReasons: [] },
      ]);

      const openToast = vi.fn();
      const { result } = renderForceSelection(openToast);

      const first = force({ id: 7 });
      const second = force({ id: 8 });

      act(() => {
        result.current.selectForceFromTile(tile([first, second]));
      });

      // Ctrl+click (append) adds the second force to the selection the map click started.
      act(() => result.current.chooseForce(second, true));

      expect(selectedIds(result)).toEqual([7, 8]);

      await waitFor(() => expect(result.current.contextActionToolbarActions).toHaveLength(1));

      act(() => result.current.contextActionToolbarActions[0].onClick());

      expect(result.current.settlementDialogTier).toBeNull();
      expect(openToast).toHaveBeenCalledWith(expect.stringContaining("Select a single force"), "info");
    });
  });

  /** Managing cargo covers the whole selection, and always opens the dialog since it also drops and exchanges cargo. */
  describe("the manage cargo action", () => {
    /** Selects the given forces, whose only available action is Manage Cargo, and returns the hook. */
    async function withTakeResources(forces: ObservedForceTile[], openToast = vi.fn()) {
      vi.mocked(getForceContextActions).mockResolvedValue([
        { actionType: "TakeResources", label: "Manage Cargo", displayOrder: 1400, isEnabled: true, disabledReasons: [] },
      ]);

      const { result } = renderForceSelection(openToast);

      act(() => {
        result.current.selectForceFromTile(tile(forces));
      });

      for (const extra of forces.slice(1)) {
        // Ctrl+click (append) adds each further force to the selection the map click started.
        act(() => result.current.chooseForce(extra, true));
      }

      await waitFor(() =>
        expect(result.current.contextActionToolbarActions.map((action) => action.key)).toEqual(["TakeResources"]),
      );

      return result;
    }

    it("opens the dialog, and closes it again", async () => {
      const result = await withTakeResources([force({ id: 7 })]);

      expect(result.current.manageResourcesDialogOpen).toBe(false);

      act(() => result.current.contextActionToolbarActions[0].onClick());

      expect(result.current.manageResourcesDialogOpen).toBe(true);

      act(() => result.current.closeManageResourcesDialog());

      expect(result.current.manageResourcesDialogOpen).toBe(false);
    });

    it("opens the dialog for a selection of several forces, with no single-force guard", async () => {
      const openToast = vi.fn();
      const result = await withTakeResources([force({ id: 7 }), force({ id: 8 })], openToast);

      expect(selectedIds(result)).toEqual([7, 8]);

      act(() => result.current.contextActionToolbarActions[0].onClick());

      expect(result.current.manageResourcesDialogOpen).toBe(true);
      expect(openToast).not.toHaveBeenCalled();
    });
  });

  describe("the movement mode action", () => {
    it("toggles the picker for a selection of several forces", async () => {
      vi.mocked(getForceContextActions).mockResolvedValue([
        { actionType: "MovementMode", label: "Movement Mode", displayOrder: 1050, isEnabled: true, disabledReasons: [] },
      ]);
      const { result } = renderForceSelection();
      const other = force({ id: 8 });

      act(() => result.current.selectForceFromTile(tile([force({ id: 7 }), other])));
      act(() => result.current.chooseForce(other, true));
      await waitFor(() => expect(result.current.contextActionToolbarActions).toHaveLength(1));

      act(() => result.current.contextActionToolbarActions[0].onClick());
      expect(result.current.movementModePickerOpen).toBe(true);

      act(() => result.current.contextActionToolbarActions[0].onClick());
      expect(result.current.movementModePickerOpen).toBe(false);
    });
  });

  describe("the initiate battle action", () => {
    beforeEach(() => {
      initiateBattle.mockReset();
      vi.mocked(getForceContextActions).mockResolvedValue([
        { actionType: "InitiateBattle", label: "Initiate Battle", displayOrder: 1310, isEnabled: true, disabledReasons: [] },
      ]);
    });

    /** Selects the given forces and presses Initiate Battle. */
    async function attackWith(forces: ObservedForceTile[], openToast = vi.fn()) {
      const { result } = renderForceSelection(openToast);

      act(() => result.current.selectForceFromTile(tile(forces)));

      for (const extra of forces.slice(1)) {
        act(() => result.current.chooseForce(extra, true));
      }

      await waitFor(() => expect(result.current.contextActionToolbarActions).toHaveLength(1));

      await act(async () => result.current.contextActionToolbarActions[0].onClick());
    }

    /** One order covers the whole selection, so every selected force attacks. */
    it("attacks with every selected force", async () => {
      initiateBattle.mockResolvedValue({ battleId: 9, campaignMapTileId: 112 });

      await attackWith([force({ id: 7 }), force({ id: 8 })]);

      await waitFor(() => expect(initiateBattle).toHaveBeenCalledTimes(1));
      expect([...initiateBattle.mock.calls[0][0]].sort()).toEqual([7, 8]);
    });

    it("shows the server's reason when the attack is refused", async () => {
      initiateBattle.mockRejectedValue(new Error("There is no enemy here to attack."));
      const openToast = vi.fn();

      await attackWith([force({ id: 7 })], openToast);

      await waitFor(() => expect(openToast).toHaveBeenCalledWith("There is no enemy here to attack.", "danger"));
    });
  });

  describe("the make contact action", () => {
    beforeEach(() => {
      makeContact.mockReset();
      vi.mocked(getForceContextActions).mockResolvedValue([
        { actionType: "MakeContact", label: "Make Contact", displayOrder: 1320, isEnabled: true, disabledReasons: [] },
      ]);
    });

    async function makeContactWith(forceId: number, openToast = vi.fn(), onIntroduced = vi.fn()) {
      const { result } = renderForceSelection(openToast, undefined, onIntroduced);

      act(() => result.current.selectForceFromTile(tile([force({ id: forceId })])));
      await waitFor(() => expect(result.current.contextActionToolbarActions).toHaveLength(1));
      await act(async () => result.current.contextActionToolbarActions[0].onClick());
    }

    /** The toolbar reaches the neighbouring tiles as well, which the encounter dialog does not. */
    it("introduces the player to everybody in reach of the selection", async () => {
      makeContact.mockResolvedValue({ introducedPlayerIds: [2, 3] });
      const onIntroduced = vi.fn();

      await makeContactWith(7, vi.fn(), onIntroduced);

      await waitFor(() => expect(onIntroduced).toHaveBeenCalledWith([2, 3]));
      expect(makeContact).toHaveBeenCalledWith({ unitInstanceIds: [7], onlyOnSharedTile: false });
    });

    it("shows the server's reason when contact is refused", async () => {
      makeContact.mockRejectedValue(new Error("There is nobody here to meet."));
      const openToast = vi.fn();

      await makeContactWith(7, openToast);

      await waitFor(() => expect(openToast).toHaveBeenCalledWith("There is nobody here to meet.", "danger"));
    });
  });

  /** Cancelling loses work, so it is always confirmed first, in the backend's wording for what the force is doing. */
  describe("a Command", () => {
    const strongMember = force({ id: 1, commandId: 40, healthyTroops: 60, campaignMovementRemaining: 2 });
    const weakMember = force({ id: 2, commandId: 40, healthyTroops: 40, campaignMovementRemaining: 1 });
    const loneForce = force({ id: 3, healthyTroops: 80 });

    function selectCommand() {
      const view = renderForceSelection();

      act(() => view.result.current.selectForceFromTile(tile([strongMember, weakMember, loneForce])));

      return view;
    }

    it("is drawn and selected as one Force, outranking a lone Force it only beats on total strength", () => {
      const { result } = selectCommand();

      expect(selectedIds(result)).toEqual([1, 2]);
      expect(result.current.selectedForceCount).toBe(1);
      expect(result.current.getVisibleForceId(tile([strongMember, weakMember, loneForce]))).toBe(1);
    });

    it("steps as a single Force, but not alongside another", () => {
      const { result } = selectCommand();
      const neighbour = { ...tile([]), x: 4, y: 4 };

      expect(result.current.getForceToStep()?.id).toBe(1);
      expect(result.current.getStepToTile(neighbour)).toEqual({ kind: "step", unitInstanceId: 1, direction: "East" });

      act(() => result.current.chooseForce(loneForce, true));

      expect(result.current.getForceToStep()).toBeNull();
      expect(result.current.getStepToTile(neighbour).kind).toBe("multiple-selected");
    });

    it("comes out of the selection whole when ctrl+clicked, and goes back in whole", () => {
      const { result } = selectCommand();

      act(() => result.current.chooseForce(strongMember, true));
      expect(selectedIds(result)).toEqual([]);

      act(() => result.current.chooseForce(strongMember, true));
      expect(selectedIds(result)).toEqual([1, 2]);
    });

    it("takes every unit's fresh state from the step, so the next step is judged on all of them", () => {
      const { result } = selectCommand();
      const arrived = [
        { ...strongMember, campaignMovementRemaining: 1 },
        { ...weakMember, campaignMovementRemaining: 0, hasCampaignMovementRemaining: false },
      ];

      act(() => result.current.onForceMoved(stepResult({ x: 4, y: 4, campaignMovementRemaining: 0, forcesOnDestination: arrived })));

      expect(result.current.selectedForces).toEqual(arrived);
      expect(result.current.forceSelectionTile?.forces).toEqual(arrived);
    });

    describe("being split", () => {
      beforeEach(() => {
        vi.mocked(getForceContextActions).mockResolvedValue([
          { actionType: "SplitForce", label: "Split Force", displayOrder: 1, isEnabled: true, disabledReasons: [], confirmationMessage: null },
        ]);
      });

      it("opens the dialog on every unit of the Command", async () => {
        const { result } = selectCommand();

        await waitFor(() => expect(result.current.contextActionToolbarActions).toHaveLength(1));
        act(() => result.current.contextActionToolbarActions[0].onClick());

        expect(result.current.splitDialogUnits).toEqual([strongMember, weakMember]);
      });

      it("is turned away while another Force is selected with it", async () => {
        const openToast = vi.fn();
        const { result } = renderForceSelection(openToast);

        act(() => result.current.selectForceFromTile(tile([strongMember, weakMember, loneForce])));
        act(() => result.current.chooseForce(loneForce, true));
        await waitFor(() => expect(result.current.contextActionToolbarActions).toHaveLength(1));
        act(() => result.current.contextActionToolbarActions[0].onClick());

        expect(result.current.splitDialogUnits).toBeNull();
        expect(openToast).toHaveBeenCalledWith(expect.stringContaining("Select a single force to split"), "info");
      });

      /** What is held here describes the Force before the split, and the map refetch does not reach it. */
      it("leaves nothing selected afterwards", () => {
        const { result } = selectCommand();

        act(() => result.current.onForceSplit());

        expect(selectedIds(result)).toEqual([]);
        expect(result.current.forceSelectionTile).toBeNull();
      });
    });
  });

  describe("the cancel activity action", () => {
    const building = { structureName: "Village" } as unknown as ObservedForceTile["building"];

    beforeEach(() => {
      cancelForceActivity.mockReset();
    });

    /** Selects the given forces, whose only available action is cancelling, and returns the hook. */
    async function withCancelActivity(forces: ObservedForceTile[], openToast = vi.fn()) {
      vi.mocked(getForceContextActions).mockResolvedValue([
        {
          actionType: "CancelActivity",
          label: "Abandon construction",
          displayOrder: 1500,
          isEnabled: true,
          disabledReasons: [],
          confirmationMessage: "The village will be lost.",
        },
      ]);

      const { result } = renderForceSelection(openToast);

      act(() => {
        result.current.selectForceFromTile(tile(forces));
      });

      for (const extra of forces.slice(1)) {
        act(() => result.current.chooseForce(extra, true));
      }

      await waitFor(() => expect(result.current.contextActionToolbarActions).toHaveLength(1));

      act(() => result.current.contextActionToolbarActions[0].onClick());

      return result;
    }

    it("asks for confirmation before sending anything, and sends nothing when the player goes back", async () => {
      const result = await withCancelActivity([force({ id: 7, building })]);

      expect(result.current.cancelActivityPrompt).toEqual({
        forceId: 7,
        label: "Abandon construction",
        message: "The village will be lost.",
      });

      act(() => result.current.closeCancelActivityDialog());

      expect(result.current.cancelActivityPrompt).toBeNull();
      expect(cancelForceActivity).not.toHaveBeenCalled();
    });

    /** The selection holds its own copy of the force, so without this the bar would go on saying it is building. */
    it("frees the force in the selection and the bar once confirmed", async () => {
      cancelForceActivity.mockResolvedValue({ unitInstanceId: 7, campaignMovementRemaining: 0, message: "Abandoned." });

      const openToast = vi.fn();
      const result = await withCancelActivity([force({ id: 7, building })], openToast);

      await act(async () => result.current.confirmCancelActivity());

      await waitFor(() => expect(result.current.cancelActivityPrompt).toBeNull());

      const freed = { building: null, campaignMovementRemaining: 0, hasCampaignMovementRemaining: false };

      expect(cancelForceActivity).toHaveBeenCalledWith(7);
      expect(result.current.selectedForces[0]).toMatchObject(freed);
      expect(result.current.forceSelectionTile?.forces[0]).toMatchObject(freed);
      expect(openToast).toHaveBeenCalledWith("Abandoned.", "success");
    });

    it("keeps the dialog open with the reason when the server refuses", async () => {
      cancelForceActivity.mockRejectedValue(new Error("It is not your turn."));

      const result = await withCancelActivity([force({ id: 7, building })]);

      await act(async () => result.current.confirmCancelActivity());

      await waitFor(() => expect(result.current.cancelActivityError).toBe("It is not your turn."));
      expect(result.current.cancelActivityPrompt).not.toBeNull();
    });

    it("turns away a selection of several forces", async () => {
      const openToast = vi.fn();
      const result = await withCancelActivity([force({ id: 7, building }), force({ id: 8, building })], openToast);

      expect(result.current.cancelActivityPrompt).toBeNull();
      expect(openToast).toHaveBeenCalledWith(expect.stringContaining("Select a single force"), "info");
    });
  });
});
