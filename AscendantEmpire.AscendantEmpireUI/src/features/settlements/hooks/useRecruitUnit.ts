import { useMutation, useQueryClient } from "@tanstack/react-query";

import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { playerMapResourcesKey } from "@/features/map/hooks/usePlayerMapResources";
import { TILE_SUSTENANCE_KEY_PREFIX } from "@/features/map/hooks/useTileSustenance";
import { TILE_SUPPORT_KEY_PREFIX } from "@/features/map/hooks/useTileSupportLevels";
import { recruitUnit, type RecruitUnitOrder } from "@/features/settlements/api/settlementUnitsApi";

export interface UnitRecruitment extends RecruitUnitOrder {
  settlementId: number;
}

/** Recruits a Unit in a settlement and refreshes the map, which now has it standing on the settlement's tile. */
export function useRecruitUnitMutation(gameId: number | undefined, playerId: number | undefined, onRecruited: (recruitment: UnitRecruitment) => void) {
  const queryClient = useQueryClient();

  return useMutation<void, Error, UnitRecruitment>({
    mutationFn: ({ settlementId, unitTemplateId, troops }) => recruitUnit(settlementId, { unitTemplateId, troops }),
    onSuccess: (_result, recruitment) => {
      void queryClient.invalidateQueries({ queryKey: playerCampaignTilesKey(gameId, playerId) });
      void queryClient.invalidateQueries({ queryKey: TILE_SUSTENANCE_KEY_PREFIX });
      void queryClient.invalidateQueries({ queryKey: TILE_SUPPORT_KEY_PREFIX });
      // The Unit may see further than the settlement, and a MapResource estimate is only reported for a tile in sight.
      void queryClient.invalidateQueries({ queryKey: playerMapResourcesKey(gameId, playerId) });

      onRecruited(recruitment);
    },
  });
}
