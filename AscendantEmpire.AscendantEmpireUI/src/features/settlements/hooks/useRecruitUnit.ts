import { useMutation, useQueryClient } from "@tanstack/react-query";

import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { playerMapResourcesKey } from "@/features/map/hooks/usePlayerMapResources";
import { TILE_SUSTENANCE_KEY_PREFIX } from "@/features/map/hooks/useTileSustenance";
import { TILE_SUPPORT_KEY_PREFIX } from "@/features/map/hooks/useTileSupportLevels";
import { recruitCommand, recruitUnit, type RecruitUnitOrder } from "@/features/settlements/api/settlementUnitsApi";

export interface UnitRecruitment extends RecruitUnitOrder {
  settlementId: number;
}

export interface CommandRecruitment {
  settlementId: number;
  units: readonly RecruitUnitOrder[];
}

/** Recruits a Unit in a settlement and refreshes the map, which now has it standing on the settlement's tile. */
export function useRecruitUnitMutation(gameId: number | undefined, playerId: number | undefined, onRecruited: (recruitment: UnitRecruitment) => void) {
  return useRecruitmentMutation<UnitRecruitment>(
    gameId,
    playerId,
    ({ settlementId, unitTemplateId, troops }) => recruitUnit(settlementId, { unitTemplateId, troops }),
    onRecruited,
  );
}

/** Recruits a Command and all of its Units in a settlement, and refreshes the map as for a single Unit. */
export function useRecruitCommandMutation(
  gameId: number | undefined,
  playerId: number | undefined,
  onRecruited: (recruitment: CommandRecruitment) => void,
) {
  return useRecruitmentMutation<CommandRecruitment>(gameId, playerId, ({ settlementId, units }) => recruitCommand(settlementId, units), onRecruited);
}

function useRecruitmentMutation<TRecruitment>(
  gameId: number | undefined,
  playerId: number | undefined,
  recruit: (recruitment: TRecruitment) => Promise<void>,
  onRecruited: (recruitment: TRecruitment) => void,
) {
  const queryClient = useQueryClient();

  return useMutation<void, Error, TRecruitment>({
    mutationFn: recruit,
    onSuccess: (_result, recruitment) => {
      void queryClient.invalidateQueries({ queryKey: playerCampaignTilesKey(gameId, playerId) });
      void queryClient.invalidateQueries({ queryKey: TILE_SUSTENANCE_KEY_PREFIX });
      void queryClient.invalidateQueries({ queryKey: TILE_SUPPORT_KEY_PREFIX });
      // The new Units may see further than the settlement, and a MapResource estimate is only reported for a tile in sight.
      void queryClient.invalidateQueries({ queryKey: playerMapResourcesKey(gameId, playerId) });

      onRecruited(recruitment);
    },
  });
}
