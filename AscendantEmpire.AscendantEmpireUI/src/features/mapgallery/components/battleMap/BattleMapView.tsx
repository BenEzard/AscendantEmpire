import { useCallback, useMemo, useState } from "react";
import { Alert, Spinner, ToolBar } from "@/components/ui";
import { useNewGameSettingsQuery } from "@/features/matchmaker/hooks/useNewGameSettings";
import { useBattleMapBiomesQuery } from "@/hooks/useBattleMapBiomes";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import { apiErrorMessages } from "@/util/apiErrors";
import { useBattleMapPreview, useBattleMapPreviewVision } from "../../hooks/useBattleMapPreview";
import { useBattleMapToolbar } from "../../hooks/useBattleMapToolbar";
import { randomSeed, seedError } from "../../tools/battleMapSeed";
import { parseSight } from "../../tools/battleMapSight";
import type { BattleMapChoice, BattleMapTile } from "../../types/BattleMapTypes";
import BattleMapPreviewGrid from "./BattleMapPreviewGrid";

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
  const [showLegend, setShowLegend] = useState(false);
  const [showSight, setShowSight] = useState(false);
  const [sight, setSight] = useState("1");
  const [clickedTile,setClickedTile] = useState<{ x: number; y: number } | null>(null);
  const selectTile = useCallback((x: number, y: number) => setClickedTile({ x, y }), []);

  const { data: biomes, error: biomeError } = useBattleMapBiomesQuery();
  const { data: settings } = useNewGameSettingsQuery(true);
  const { map, error, isFetching, refetch } = useBattleMapPreview({ mapId, x: tile.x, y: tile.y, ...request });

  const shownSeedError = hasTriedToGenerate ? seedError(draft.seed) : null;

  // Looked up by coordinate, so a new map shows the same spot, and a smaller one drops a tile it no longer has.
  const selectedTile = clickedTile == null ? undefined : map?.tiles.find((tile) => tile.x === clickedTile.x && tile.y === clickedTile.y);
  const selectedBiomeName = biomes?.find((biome) => biome.battleMapBiomeType === selectedTile?.battleMapBiomeTypeId)?.name ?? "(unknown biome)";

  // The seed and size come from the map on screen, which stays while another loads or fails.
  const sightValue = parseSight(sight);
  const visionQuery = useBattleMapPreviewVision(
    showSight && map && selectedTile && sightValue != null
      ? { mapId, x: tile.x, y: tile.y, seed: map.seed, size: map.size, battleX: selectedTile.x, battleY: selectedTile.y, sight: sightValue }
      : null,
  );
  const seenTiles = visionQuery.data?.seenTiles;
  const seenTileKeys = useMemo(() => seenTiles && new Set(seenTiles.map((seen) => `${seen.x},${seen.y}`)), [seenTiles]);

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
    showLegend,
    setShowLegend,
    showSight,
    setShowSight,
    sight,
    setSight,
    isSightInvalid: sightValue == null,
    onClose,
  });

  const problems = [
    shownSeedError,
    error && `Battle Map failed: ${apiErrorMessages(error).join(" ")}`,
    biomeError && `Biomes failed: ${apiErrorMessages(biomeError).join(" ")}`,
    visionQuery.error && `Line of sight failed: ${apiErrorMessages(visionQuery.error).join(" ")}`,
  ].filter(Boolean);

  return (
    <>
      <ToolBar
        groups={groups}
        containerClassName="toolbar flex justify-start border-b border-slate-200 bg-stone-100 sticky top-0 z-10"
        trailing={
          <span className="flex items-center gap-2 truncate text-sm text-slate-700">
            {(isFetching || visionQuery.isFetching) && <Spinner size="sm" />}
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

      <div className="mt-3">
        {map && (
          <BattleMapPreviewGrid
            size={map.size}
            tiles={map.tiles}
            biomes={biomes ?? NO_BIOMES}
            showNumbers={showNumbers}
            showLegend={showLegend}
            circledTile={selectedTile}
            outlinedTileKeys={seenTileKeys}
            onTileClick={selectTile}
          />
        )}
      </div>

      {selectedTile && (
        <div className="tile-toolbar fixed bottom-4 left-1/2 z-20 -translate-x-1/2" aria-label="Tile toolbar">
          <span className="tile-toolbar__heading">
            <span className="tile-toolbar__terrain">
              {selectedBiomeName}, height {selectedTile.altitudeLevel}
            </span>
            <span className="tile-toolbar__coordinates">
              ({selectedTile.x}, {selectedTile.y})
            </span>
          </span>
        </div>
      )}
    </>
  );
}
