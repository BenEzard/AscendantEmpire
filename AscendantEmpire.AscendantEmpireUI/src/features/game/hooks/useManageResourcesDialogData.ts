import { useMemo } from "react";
import type { TakeResourcesOptions } from "@/features/game/api/takeResourcesApi";
import type { AssetStack, TakeResourcesForce, TileAssetStack } from "../components/takeResourcesCargo";
import { useTakeResourcesOptionsQuery } from "./useTakeResources";

/**
 * What the Manage Cargo dialog opens with, read from the options endpoint and put into the dialog's own vocabulary.
 *
 * Every figure the dialog prices a drag against — capacities, weights, turns remaining, what each force is already carrying —
 * comes from the server, so the plan the player builds is one the order can actually honour. The map's own view of the forces
 * is deliberately not mixed in: two sources for a capacity is two answers.
 */
export function useManageResourcesDialogData(
  forceIds: readonly number[] | null,
  imageSrcByUnitTemplateId: ReadonlyMap<number, string> | undefined,
): {
  tileAssets: readonly TileAssetStack[];
  forces: readonly TakeResourcesForce[];
  dropsIntoSettlement: boolean;
  isLoading: boolean;
  errorMessage: string | undefined;
} {
  const { data, isPending, isFetching, error } = useTakeResourcesOptionsQuery(forceIds);

  const tileAssets = useMemo(() => (data == null ? [] : data.tileAssets.map(toTileStack)), [data]);

  const forces = useMemo(
    () =>
      data == null
        ? []
        : data.forces.map<TakeResourcesForce>((force) => ({
            forceId: force.unitInstanceId,
            displayName: force.displayName,
            imageSrc: imageSrcByUnitTemplateId?.get(force.unitTemplateId),
            healthyIndividuals: force.healthyCount,
            injuredIndividuals: force.injuredCount,
            initialStrength: force.initialStrength,
            movementRemaining: force.campaignMovementRemaining,
            movementPoints: force.campaignMovementPoints,
            turnRemaining: force.turnRemaining,
            capacity: force.carryingCapacity,
            capacityPerIndividual: force.carryingCapacityPerIndividual,
            carrying: force.carrying.map(toStack),
          })),
    [data, imageSrcByUnitTemplateId],
  );

  return {
    tileAssets,
    forces,
    dropsIntoSettlement: data?.dropsIntoSettlement ?? false,
    // A refetch counts as loading here because the dialog is rebuilt from whatever arrives, and showing the old tile against
    // the new holds would be a plan priced against two different moments.
    isLoading: forceIds != null && (isPending || isFetching),
    errorMessage: error == null ? undefined : error instanceof Error ? error.message : "Those forces could not be read.",
  };
}

function toStack(stack: TakeResourcesOptions["forces"][number]["carrying"][number]): AssetStack {
  return {
    assetId: stack.assetId,
    displayName: stack.assetDisplayName,
    iconPath: stack.iconPath,
    quantity: stack.quantity,
    carryingWeight: stack.carryingWeight,
  };
}

function toTileStack(stack: TakeResourcesOptions["tileAssets"][number]): TileAssetStack {
  return { ...toStack(stack), isEstimate: stack.isEstimate };
}
