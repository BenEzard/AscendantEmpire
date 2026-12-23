import { useState } from "react";
import BattleMapGrid from "@/components/map/BattleMapGrid";
import { Alert, Spinner, ToolBar } from "@/components/ui";
import { useNewGameSettingsQuery } from "@/features/matchmaker/hooks/useNewGameSettings";
import { useBattleMapBiomesQuery } from "@/hooks/useBattleMapBiomes";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import { apiErrorMessages } from "@/util/apiErrors";
import { useBattleMapPreview } from "../../hooks/useBattleMapPreview";
import { useBattleMapToolbar } from "../../hooks/useBattleMapToolbar";
import { randomSeed, seedError } from "../../tools/battleMapSeed";
import type { BattleMapChoice, BattleMapTile } from "../../types/BattleMapTypes";

/** One shared empty list, so the grid is not redrawn while the biomes load. */
const NO_BIOMES: BattleMapBiome[] = [];

export interface BattleMapViewProps {
  mapId: number;
  tile: BattleMapTile;
  initial: BattleMapChoice;
  /** Every seed and size that is asked for, so the editor can offer them again. */
  onChoiceChange: (choice: BattleMapChoice) => void;
  onClose: () => void;
}

/** A generated Battle Map with its own toolbar, shown in place of the campaign map. Nothing here is saved. */
export default function BattleMapView({ mapId, tile, initial, onChoiceChange, onClose }: BattleMapViewProps) {
  // The draft is what the controls show; the request is what was last asked for.
  const [draft, setDraft] = useState(initial);
  const [request, setRequest] = useState(initial);
  const [hasTriedToGenerate, setHasTriedToGenerate] = useState(false);
  const [showNumbers, setShowNumbers] = useState(false);

  const { data: biomes, error: biomeError } = useBattleMapBiomesQuery();
  const { data: settings } = useNewGameSettingsQuery(true);
  const { map, error, isFetching, refetch } = useBattleMapPreview({ mapId, x: tile.x, y: tile.y, ...request });

  const shownSeedError = hasTriedToGenerate ? seedError(draft.seed) : null;

  const ask = (choice: BattleMapChoice) => {
    setHasTriedToGenerate(false);
    setDraft(choice);
    onChoiceChange(choice);

    // The same request again changes no state, so it has to be asked for directly.
    if (choice.seed === request.seed && choice.size === request.size) {
      refetch();
    } else {
      setRequest(choice);
    }
  };

  const generate = () => {
    if (seedError(draft.seed) != null) {
      setHasTriedToGenerate(true);
      return;
    }

    ask({ ...draft, seed: draft.seed.trim() });
  };

  const groups = useBattleMapToolbar({
    draft,
    setDraft,
    isSeedInvalid: shownSeedError != null,
    sizeLimits: settings?.battleMapSettings ?? null,
    onGenerate: generate,
    onRandom: () => ask({ ...draft, seed: randomSeed() }),
    showNumbers,
    setShowNumbers,
    onClose,
  });

  const problems = [
    shownSeedError,
    error && `Battle Map failed: ${apiErrorMessages(error).join(" ")}`,
    biomeError && `Biomes failed: ${apiErrorMessages(biomeError).join(" ")}`,
  ].filter(Boolean);

  return (
    <>
      <ToolBar
        groups={groups}
        containerClassName="toolbar flex justify-start border-b border-slate-200 bg-stone-100 sticky top-0 z-10"
        trailing={
          <span className="flex items-center gap-2 truncate text-sm text-slate-700">
            {isFetching && <Spinner size="sm" />}
            Tile ({tile.x}, {tile.y}): {tile.description}
          </span>
        }
      />

      {problems.length > 0 && (
        <div role="alert">
          {problems.map((problem) => (
            <Alert key={problem} variant="danger">
              {problem}
            </Alert>
          ))}
        </div>
      )}

      <div className="mt-3">{map && <BattleMapGrid size={map.size} tiles={map.tiles} biomes={biomes ?? NO_BIOMES} showNumbers={showNumbers} />}</div>
    </>
  );
}
