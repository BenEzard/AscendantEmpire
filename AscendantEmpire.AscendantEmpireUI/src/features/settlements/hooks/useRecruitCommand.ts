import { useMutation, useQueryClient } from "@tanstack/react-query";

import { playerCampaignTilesKey } from "@/features/map/hooks/useCampaignMapTiles";
import { playerMapResourcesKey } from "@/features/map/hooks/usePlayerMapResources";
import { TILE_SUSTENANCE_KEY_PREFIX } from "@/features/map/hooks/useTileSustenance";
import { TILE_SUPPORT_KEY_PREFIX } from "@/features/map/hooks/useTileSupportLevels";
import { recruitCommand, type RecruitedCommand, type UnitToRecruit } from "@/features/settlements/api/settlementCommandsApi";

export interface CommandRecruitment {
  settlementId: number;
  units: readonly UnitToRecruit[];
}

/** Recruits a Command in a settlement and refreshes the map, which now has it standing on the settlement's tile. */
export function useRecruitCommandMutation(
  gameId: number | undefined,
  playerId: number | undefined,
  onRecruited: (command: RecruitedCommand, recruitment: CommandRecruitment) => void,
) {
  const queryClient = useQueryClient();

  return useMutation<RecruitedCommand, Error, CommandRecruitment>({
    mutationFn: ({ settlementId, units }) => recruitCommand(settlementId, units),
    onSuccess: (command, recruitment) => {
      void queryClient.invalidateQueries({ queryKey: playerCampaignTilesKey(gameId, playerId) });
      void queryClient.invalidateQueries({ queryKey: TILE_SUSTENANCE_KEY_PREFIX });
      void queryClient.invalidateQueries({ queryKey: TILE_SUPPORT_KEY_PREFIX });
      // The new Units may see further than the settlement, and a MapResource estimate is only reported for a tile in sight.
      void queryClient.invalidateQueries({ queryKey: playerMapResourcesKey(gameId, playerId) });

      onRecruited(command, recruitment);
    },
  });
}
