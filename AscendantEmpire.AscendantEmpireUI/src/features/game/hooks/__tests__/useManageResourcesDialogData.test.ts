import { renderHook } from "@testing-library/react";
import type { TakeResourcesOptions } from "../../api/takeResourcesApi";
import { useManageResourcesDialogData } from "../useManageResourcesDialogData";

// The query itself is React Query's business. What this file pins is the translation into the dialog's own vocabulary, so the
// read is stubbed and only its shape matters.
const useTakeResourcesOptionsQuery = vi.hoisted(() => vi.fn());

vi.mock("../useTakeResources", () => ({ useTakeResourcesOptionsQuery }));

function options(overrides: Partial<TakeResourcesOptions> = {}): TakeResourcesOptions {
  return { tileAssets: [], forces: [], dropsIntoSettlement: false, ...overrides };
}

function stub(data: TakeResourcesOptions | undefined, extra: { isPending?: boolean; isFetching?: boolean; error?: unknown } = {}) {
  useTakeResourcesOptionsQuery.mockReturnValue({ data, isPending: false, isFetching: false, error: null, ...extra });
}

describe("useManageResourcesDialogData", () => {
  it("renames the wire's asset fields to the dialog's own", () => {
    stub(
      options({
        tileAssets: [
          { assetId: 7, assetDisplayName: "Berries", iconPath: "/assets/berries.png", quantity: 240, carryingWeight: 1, isEstimate: true },
        ],
      }),
    );

    const { result } = renderHook(() => useManageResourcesDialogData([4], undefined));

    expect(result.current.tileAssets[0]).toEqual({
      assetId: 7,
      displayName: "Berries",
      iconPath: "/assets/berries.png",
      quantity: 240,
      carryingWeight: 1,
      isEstimate: true,
    });
  });

  /** The server owns the capacity and the turn; the artwork is the one thing the client already holds per template. */
  it("takes every figure from the server and only the image from the template lookup", () => {
    stub(
      options({
        forces: [
          {
            unitInstanceId: 4,
            displayName: "Vanguard",
            unitTemplateId: 2,
            healthyCount: 90,
            injuredCount: 10,
            initialStrength: 100,
            campaignMovementRemaining: 0.5,
            campaignMovementPoints: 1,
            turnRemaining: 0.5,
            carryingCapacity: 270,
            carryingCapacityPerIndividual: 3,
            carrying: [{ assetId: 7, assetDisplayName: "Berries", iconPath: "/assets/berries.png", quantity: 20, carryingWeight: 1 }],
          },
        ],
      }),
    );

    const { result } = renderHook(() => useManageResourcesDialogData([4], new Map([[2, "/units/settler.png"]])));

    expect(result.current.forces[0]).toEqual({
      forceId: 4,
      displayName: "Vanguard",
      imageSrc: "/units/settler.png",
      healthyIndividuals: 90,
      injuredIndividuals: 10,
      initialStrength: 100,
      movementRemaining: 0.5,
      movementPoints: 1,
      turnRemaining: 0.5,
      capacity: 270,
      capacityPerIndividual: 3,
      carrying: [{ assetId: 7, displayName: "Berries", iconPath: "/assets/berries.png", quantity: 20, carryingWeight: 1 }],
    });
  });

  /** The dialog is rebuilt from whatever arrives, so showing the old tile beside the new holds would price a plan against two moments. */
  it("counts a refetch as loading", () => {
    stub(options(), { isFetching: true });

    const { result } = renderHook(() => useManageResourcesDialogData([4], undefined));

    expect(result.current.isLoading).toBe(true);
  });

  it("reports nothing as loading while the dialog is closed", () => {
    stub(undefined, { isPending: true });

    const { result } = renderHook(() => useManageResourcesDialogData(null, undefined));

    expect(result.current.isLoading).toBe(false);
  });

  it("passes on whether a drop here goes into the player's settlement", () => {
    stub(options({ dropsIntoSettlement: true }));

    const { result } = renderHook(() => useManageResourcesDialogData([4], undefined));

    expect(result.current.dropsIntoSettlement).toBe(true);
  });

  it("passes a refusal's own wording through", () => {
    stub(undefined, { error: new Error("Those forces are not in this game.") });

    const { result } = renderHook(() => useManageResourcesDialogData([4], undefined));

    expect(result.current.errorMessage).toBe("Those forces are not in this game.");
  });
});
