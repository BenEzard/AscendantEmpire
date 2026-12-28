import { useCallback, useMemo, useState } from "react";
import { FaArrowLeft } from "react-icons/fa6";
import { Alert, Button, Spinner, inputClass } from "@/components/ui";
import type { BattleMapPosition, BattleMapUnit } from "@/features/game/api/playerBattleMapApi";
import SplitSelectedForceDialog from "@/features/game/components/splitForce/SplitSelectedForceDialog";
import { useBattleMapVisionQuery, usePlayerBattleMapQuery } from "@/features/game/hooks/usePlayerBattleMap";
import { nameOfPeople } from "@/features/game/unknownPeople";
import { useBattleMapBiomesQuery } from "@/hooks/useBattleMapBiomes";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import { apiErrorMessages } from "@/util/apiErrors";
import BattleMapGrid, { type BattleMapGridUnit } from "./BattleMapGrid";
import ForceDeploymentPanel from "./ForceDeploymentPanel";
import { selectBattleMapView } from "./selectBattleMapView";

/** One shared empty list, so the grid is not redrawn while the biomes load. */
const NO_BIOMES: BattleMapBiome[] = [];

/** Matches the server's limit. */
const MAXIMUM_SIGHT = 1_000;

/** Keeps the side panels clear of the sticky header as the board scrolls. */
const HEADER_CLEARANCE_PX = 64;

export interface BattleMapScreenProps {
  gameId: number | undefined;
  playerId: number | undefined;
  tile: BattleMapPosition;
  /** The Unit whose Battle button opened the map, or null when it was opened from the tile. */
  initialUnitId: number | null;
  /** Whether a click shows what a Unit would see from that tile, rather than selecting. */
  isCheckingVision: boolean;
  /** Where the game's fixed toolbar ends, so the header can stay in view below it. */
  toolbarBottomPx: number;
  factionNameByPlayerId: ReadonlyMap<number, string>;
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  unitNameByUnitTemplateId?: ReadonlyMap<number, string>;
  onClose: () => void;
}

/** A battle map shown in place of the campaign map, under the fog of whichever Force is selected. */
export default function BattleMapScreen({
  gameId,
  playerId,
  tile,
  initialUnitId,
  isCheckingVision,
  toolbarBottomPx,
  factionNameByPlayerId,
  unitImageSrcByUnitTemplateId,
  unitNameByUnitTemplateId,
  onClose,
}: BattleMapScreenProps) {
  const [selectedUnitId, setSelectedUnitId] = useState(initialUnitId);
  const [showNumbers, setShowNumbers] = useState(false);
  const [showLegend, setShowLegend] = useState(false);
  const [sight, setSight] = useState("1");
  const [visionTile, setVisionTile] = useState<BattleMapPosition | null>(null);
  const [splittingCommandId, setSplittingCommandId] = useState<number | null>(null);

  if (!isCheckingVision && visionTile != null) {
    setVisionTile(null);
  }

  const sightValue = sight.trim() === "" ? NaN : Number(sight);
  const isSightValid = sightValue >= 0 && sightValue <= MAXIMUM_SIGHT;
  const isVisionShown = isCheckingVision && visionTile != null && isSightValid;

  const { data: biomes, error: biomeError } = useBattleMapBiomesQuery();
  const mapQuery = usePlayerBattleMapQuery(gameId, playerId, tile.x, tile.y);
  const visionQuery = useBattleMapVisionQuery(isVisionShown ? { ...tile, battleX: visionTile.x, battleY: visionTile.y, sight: sightValue } : null);

  const map = mapQuery.data;
  const vision = isVisionShown ? visionQuery.data : undefined;

  const selection = useMemo(() => (map ? selectBattleMapView(map, selectedUnitId) : null), [map, selectedUnitId]);
  const visionTileKeys = useMemo(
    () => (vision ? new Set(vision.tiles.filter((seen) => seen.isWatched).map((seen) => `${seen.x},${seen.y}`)) : null),
    [vision],
  );

  const ownUnits = map?.units;
  const enemies = selection?.enemies;

  const units = useMemo(() => {
    const describe = (unit: BattleMapUnit) => `${unitNameByUnitTemplateId?.get(unit.unitTemplateId) ?? "Unit"}, ${unit.healthyTroops + unit.injuredTroops} troops`;

    return [
      ...(ownUnits ?? []).map<BattleMapGridUnit>((unit) => ({ ...unit, label: describe(unit) })),
      // A vision check is not any Force's view, so nobody's enemies belong on it.
      ...(vision ? [] : (enemies ?? [])).map<BattleMapGridUnit>((unit) => ({
        ...unit,
        label: `${nameOfPeople(unit.ownerPlayerId, factionNameByPlayerId)}: ${describe(unit)}`,
      })),
    ];
  }, [ownUnits, enemies, vision, factionNameByPlayerId, unitNameByUnitTemplateId]);

  const handleTileClick = useCallback(
    (x: number, y: number) => {
      if (isCheckingVision) {
        setVisionTile({ x, y });
      } else {
        setSelectedUnitId(null);
      }
    },
    [isCheckingVision],
  );

  const handleUnitClick = useCallback(
    (unitId: number) => {
      if (isCheckingVision) {
        const clicked = units.find((unit) => unit.id === unitId);

        if (clicked) {
          setVisionTile({ x: clicked.x, y: clicked.y });
        }
      } else if (ownUnits?.some((unit) => unit.id === unitId)) {
        setSelectedUnitId(unitId);
      }
    },
    [isCheckingVision, units, ownUnits],
  );

  const undeployedUnits = map?.undeployedUnits ?? [];
  const splittingUnits = splittingCommandId == null ? [] : undeployedUnits.filter((unit) => unit.commandId === splittingCommandId);

  const deploymentPanelProps = {
    units: undeployedUnits,
    unitImageSrcByUnitTemplateId,
    unitNameByUnitTemplateId,
    onSplitCommand: setSplittingCommandId,
  };

  const sidePanelTopPx = toolbarBottomPx + HEADER_CLEARANCE_PX;
  const sidePanelProps = {
    className: "sticky w-40 shrink-0 overflow-y-auto",
    style: { top: sidePanelTopPx, maxHeight: `calc(100vh - ${sidePanelTopPx}px)` },
  };

  const failedQuery = [mapQuery, ...(isVisionShown ? [visionQuery] : [])].find((query) => query.error != null);
  const problems = [...(failedQuery ? apiErrorMessages(failedQuery.error) : []), ...(biomeError ? apiErrorMessages(biomeError) : [])];

  return (
    <section aria-label={`Battle map (${tile.x}, ${tile.y})`}>
      <header
        className="z-10 flex flex-wrap items-center gap-3 border-b border-slate-200 bg-stone-100 px-3 py-2"
        style={{ position: "sticky", top: toolbarBottomPx }}>
        <Button variant="outline-secondary" onClick={onClose}>
          <FaArrowLeft aria-hidden /> Campaign Map
        </Button>
        <h2 className="m-0 text-base font-semibold">
          Battle map ({tile.x}, {tile.y})
        </h2>
        <Button variant={showNumbers ? "primary" : "outline-primary"} aria-pressed={showNumbers} onClick={() => setShowNumbers((shown) => !shown)}>
          Heights
        </Button>
        <Button variant={showLegend ? "primary" : "outline-primary"} aria-pressed={showLegend} onClick={() => setShowLegend((shown) => !shown)}>
          Legend
        </Button>
        {isCheckingVision && (
          <label className="flex items-center gap-2 text-sm">
            Sight
            <span className="w-24">
              <input
                type="number"
                min={0}
                max={MAXIMUM_SIGHT}
                step="any"
                className={inputClass}
                value={sight}
                onChange={(event) => setSight(event.target.value)}
              />
            </span>
          </label>
        )}
        {(mapQuery.isFetching || visionQuery.isFetching) && <Spinner size="sm" />}
      </header>

      {problems.length > 0 && (
        <div role="alert" className="mt-3">
          <Alert variant="danger" className="flex items-center justify-between gap-3">
            <span>{problems.join(" ")}</span>
            {failedQuery && (
              <Button variant="outline-secondary" onClick={() => void failedQuery.refetch()}>
                Try again
              </Button>
            )}
          </Alert>
        </div>
      )}

      {map && selection && (
        <div className="mt-3 flex flex-col gap-3">
          <ForceDeploymentPanel area="North" {...deploymentPanelProps} />
          <div className="flex items-start gap-3">
            <ForceDeploymentPanel area="West" {...deploymentPanelProps} {...sidePanelProps} />
            <div className="min-w-0 grow">
              <BattleMapGrid
                size={vision?.size ?? map.size}
                tiles={vision?.tiles ?? map.tiles}
                biomes={biomes ?? NO_BIOMES}
                showNumbers={showNumbers}
                showLegend={showLegend}
                watchedTileKeys={visionTileKeys ?? selection.watchedTileKeys}
                units={units}
                selectedUnitIds={selection.selectedUnitIds}
                initialUnitId={initialUnitId}
                unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
                onTileClick={handleTileClick}
                onUnitClick={handleUnitClick}
              />
            </div>
            <ForceDeploymentPanel area="East" {...deploymentPanelProps} {...sidePanelProps} />
          </div>
          <ForceDeploymentPanel area="South" {...deploymentPanelProps} />
          <ForceDeploymentPanel area="Centre" {...deploymentPanelProps} />
        </div>
      )}

      <SplitSelectedForceDialog
        units={splittingUnits}
        battleGroupNumberByUnitId={new Map(splittingUnits.map((unit) => [unit.id, unit.battleGroupNumber]))}
        gameId={gameId}
        playerId={playerId}
        onClose={() => setSplittingCommandId(null)}
      />
    </section>
  );
}
