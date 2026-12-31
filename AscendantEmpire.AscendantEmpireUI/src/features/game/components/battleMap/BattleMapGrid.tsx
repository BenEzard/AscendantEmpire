import React from "react";
import { BATTLE_MAP_BORDER_TILES } from "@/components/map/battleMapBorder";
import BiomeTextureLayer, { hasBiomeTexture, type TexturedTile } from "@/components/map/BiomeTextureLayer";
import FogLayer, { type FoggedTile } from "@/components/map/FogLayer";
import HeightNumbersLayer from "@/components/map/HeightNumbersLayer";
import HeightReliefLayer from "@/components/map/HeightReliefLayer";
import TreeLayer from "@/components/map/TreeLayer";
import { useHoldGesture } from "@/components/map/useHoldGesture";
import ObservedForce from "@/features/map/components/ObservedForce";
import type { BattleMapBiome, BattleMapBiomeType } from "@/types/map/BattleMapBiome";
import type { BiomeType } from "@/types/map/Biome";
import BattleMapLegend from "./BattleMapLegend";
import type { TileBlock } from "./deploymentArea";
import DeploymentAreaLayer from "./DeploymentAreaLayer";

const TILE_SIZE_PX = 50;
const BORDER_PX = BATTLE_MAP_BORDER_TILES * TILE_SIZE_PX;

const CONTAINER_STYLE: React.CSSProperties = { overflow: "auto", border: "1px solid rgba(0,0,0,0.125)", flex: "1 1 auto", minWidth: 0 };
const OVERLAY_LAYER_STYLE: React.CSSProperties = { position: "relative", width: "fit-content" };

const GAMEPLAY_AREA_STYLE: React.CSSProperties = {
  position: "absolute",
  top: BORDER_PX,
  right: BORDER_PX,
  bottom: BORDER_PX,
  left: BORDER_PX,
  border: "3px solid #dc2626",
  pointerEvents: "none",
};

const BLOCKED_TILE_INSET_PX = 4;
const BLOCKED_TILE_SIZE_PX = TILE_SIZE_PX - 2 * BLOCKED_TILE_INSET_PX;

/** Dashed and inset, to be told apart from the solid line round the playable area. */
const BLOCKED_TILE_STYLE: React.CSSProperties = {
  position: "absolute",
  width: BLOCKED_TILE_SIZE_PX,
  height: BLOCKED_TILE_SIZE_PX,
  border: "2px dashed #dc2626",
  pointerEvents: "none",
};

const NO_UNITS:readonly BattleMapGridUnit[] = [];

/** A tile whose biome is null has not been explored, and nothing else about it is known either. */
export interface BattleMapGridTile {
  x: number;
  y: number;
  /** The campaign family, which decides the kind of tree. */
  biomeTypeId: BiomeType | null;
  /** The detailed ground cover, which decides the fill, texture and name. */
  battleMapBiomeTypeId: BattleMapBiomeType | null;
  altitudeLevel: number | null;
  hasTree?: boolean | null;
}

export interface BattleMapGridUnit {
  id: number;
  x: number;
  y: number;
  unitTemplateId: number;
  healthyTroops: number;
  injuredTroops: number;
  initialStrength: number;
  /** What the Unit is called in its tooltip and to a screen reader. */
  label: string;
}

export interface BattleMapGridProps {
  size: number;
  tiles: readonly BattleMapGridTile[];
  /** The Battle Map Biome catalogue. */
  biomes: readonly BattleMapBiome[];
  showNumbers: boolean;
  showLegend?: boolean;
  /** Tiles in sight, as `"x,y"`. Omitted means there is no fog. */
  watchedTileKeys?: ReadonlySet<string>;
  units?: readonly BattleMapGridUnit[];
  selectedUnitIds?: ReadonlySet<number>;
  /** Tiles the selected Force cannot enter. */
  blockedTiles?: readonly { x: number; y: number }[];
  /** The Unit to scroll to when the grid first appears. */
  initialUnitId?: number | null;
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  onTileClick?: (x: number, y: number) => void;
  /** Called while the pointer is still down. The click that ends the hold is not reported. */
  onTileHold?: (x: number, y: number) => void;
  onUnitClick?: (unitId: number) => void;
  /** The tiles to mark as a deployment area, or null for none. */
  deploymentArea?: TileBlock | null;
  /** Given only while a Force is dragged. Without it, clicks pass through the marked tiles. */
  onDeploymentDrop?: (x: number, y: number) => void;
  /** Tiles to scroll to: sideways for a single column, otherwise to the first row. A new object scrolls again. */
  scrollTarget?: TileBlock | null;
}

/** A Battle Map as a grid of biome-coloured, textured tiles, with its heights and trees drawn over them, then any fog, then any Units; and a legend beside it. */
const BattleMapGrid = React.memo(function BattleMapGrid({
  size,
  tiles,
  biomes,
  showNumbers,
  showLegend = false,
  watchedTileKeys,
  units = NO_UNITS,
  selectedUnitIds,
  blockedTiles,
  initialUnitId,
  unitImageSrcByUnitTemplateId,
  onTileClick,
  onTileHold,
  onUnitClick,
  deploymentArea,
  onDeploymentDrop,
  scrollTarget,
}: BattleMapGridProps) {
  const containerRef = React.useRef<HTMLDivElement>(null);
  const scrollTargetRowRef = React.useRef<HTMLDivElement>(null);
  const initialUnitRef = React.useRef<HTMLButtonElement>(null);
  const { startHold, cancelHold, consumeHold } = useHoldGesture();

  // Read when the hold completes, so that it acts on where the selected Force stands by then.
  const onTileHoldRef = React.useRef(onTileHold);
  onTileHoldRef.current = onTileHold;

  // Optional-called because jsdom doesn't implement scrollIntoView.
  React.useEffect(() => {
    initialUnitRef.current?.scrollIntoView?.({ block: "center", inline: "center" });
  }, []);

  React.useEffect(() => {
    const container = containerRef.current;

    if (!scrollTarget || !container) {
      return;
    }

    if (scrollTarget.left === scrollTarget.right) {
      // scrollIntoView would also move the page, which a column as tall as the map never needs.
      container.scrollTo?.({ left: (scrollTarget.left + 0.5) * TILE_SIZE_PX - container.clientWidth / 2, behavior: "smooth" });
    } else {
      // Centred, as the toolbar and header would cover a row at the top of the page.
      scrollTargetRowRef.current?.scrollIntoView?.({ block: "center", inline: "nearest", behavior: "smooth" });
    }
  }, [scrollTarget]);

  // Pattern ids are document-wide, so each grid gets its own; useId's colons are not safe inside url(#…).
  const textureIdPrefix = `biome-texture${React.useId().replace(/[^a-zA-Z0-9]/g, "")}`;

  const biomeByType = React.useMemo(() => new Map(biomes.map((biome) => [biome.battleMapBiomeType, biome])), [biomes]);

  const texturedTiles = React.useMemo(
    () =>
      tiles.flatMap<TexturedTile>((tile) => {
        const icon = tile.battleMapBiomeTypeId == null ? null : biomeByType.get(tile.battleMapBiomeTypeId)?.mapEditorIcon;

        return hasBiomeTexture(icon) ? [{ x: tile.x, y: tile.y, icon }] : [];
      }),
    [tiles, biomeByType],
  );

  const legendBiomes = React.useMemo(() => {
    const present = new Set(tiles.map((tile) => tile.battleMapBiomeTypeId));

    return biomes.filter((biome) => present.has(biome.battleMapBiomeType));
  }, [tiles, biomes]);

  const altitudes = React.useMemo(() => {
    const rows = Array.from({ length: size }, () => new Array<number | null>(size).fill(null));

    for (const tile of tiles) {
      rows[tile.y][tile.x] = tile.altitudeLevel;
    }

    return rows;
  }, [size, tiles]);

  const trees = React.useMemo(
    () => tiles.flatMap((tile) => (tile.hasTree && tile.biomeTypeId != null ? [{ x: tile.x, y: tile.y, biomeType: tile.biomeTypeId }] : [])),
    [tiles],
  );

  const foggedTiles = React.useMemo(() => {
    if (watchedTileKeys == null) {
      return [];
    }

    return tiles.flatMap<FoggedTile>(({ x, y, biomeTypeId }) => {
      if (biomeTypeId == null) {
        return [{ x, y, state: "unexplored" }];
      }

      return watchedTileKeys.has(`${x},${y}`) ? [] : [{ x, y, state: "unwatched" }];
    });
  }, [tiles, watchedTileKeys]);

  const forces = React.useMemo(() => groupByTile(units), [units]);

  // Placed by coordinate, so the drawing does not depend on the order the tiles arrive in.
  const tileElements = React.useMemo(
    () =>
      tiles.map((tile) => {
        const biome = tile.battleMapBiomeTypeId == null ? undefined : biomeByType.get(tile.battleMapBiomeTypeId);
        const description = tile.biomeTypeId == null ? "Unexplored" : `${biome?.name ?? "(unknown biome)"}, height ${tile.altitudeLevel}`;

        return (
          <div
            key={`${tile.x},${tile.y}`}
            title={`(${tile.x}, ${tile.y}); ${description}`}
            onPointerDown={(event) => startHold(event, () => onTileHoldRef.current?.(tile.x, tile.y))}
            onPointerUp={cancelHold}
            onPointerLeave={cancelHold}
            onPointerCancel={cancelHold}
            onClick={() => {
              if (!consumeHold()) {
                onTileClick?.(tile.x, tile.y);
              }
            }}
            style={{
              gridColumn: tile.x + 1,
              gridRow: tile.y + 1,
              background: biome?.mapEditorHtmlColor?.trim() || "rgba(0,0,0,0.03)",
              border: "1px solid rgba(0,0,0,0.12)",
            }}
          />
        );
      }),
    [tiles, biomeByType, onTileClick, startHold, cancelHold, consumeHold],
  );

  return (
    <div className="flex items-start gap-3">
      <div ref={containerRef} style={CONTAINER_STYLE}>
        <div style={OVERLAY_LAYER_STYLE}>
          <div
            style={{
              display: "grid",
              gridTemplateColumns: `repeat(${size}, ${TILE_SIZE_PX}px)`,
              gridTemplateRows: `repeat(${size}, ${TILE_SIZE_PX}px)`,
            }}>
            {tileElements}
          </div>

          <BiomeTextureLayer tiles={texturedTiles} columns={size} rows={size} tileSizePx={TILE_SIZE_PX} idPrefix={textureIdPrefix} />
          <HeightReliefLayer altitudes={altitudes} tileSizePx={TILE_SIZE_PX} />
          <TreeLayer trees={trees} columns={size} rows={size} tileSizePx={TILE_SIZE_PX} />
          {showNumbers && <HeightNumbersLayer altitudes={altitudes} tileSizePx={TILE_SIZE_PX} />}
          {watchedTileKeys != null && <FogLayer tiles={foggedTiles} columns={size} rows={size} tileSizePx={TILE_SIZE_PX} />}

          <div style={GAMEPLAY_AREA_STYLE} aria-hidden="true" data-testid="gameplay-area" />
          {blockedTiles?.map(({ x, y }) => (
            <div
              key={`${x},${y}`}
              style={{ ...BLOCKED_TILE_STYLE, left: x * TILE_SIZE_PX + BLOCKED_TILE_INSET_PX, top: y * TILE_SIZE_PX + BLOCKED_TILE_INSET_PX }}
              aria-hidden="true"
              data-testid={`blocked-tile-${x}-${y}`}
            />
          ))}
          {scrollTarget && (
            <div
              ref={scrollTargetRowRef}
              className="pointer-events-none absolute"
              style={{
                left: scrollTarget.left * TILE_SIZE_PX,
                top: scrollTarget.top * TILE_SIZE_PX,
                width: (scrollTarget.right - scrollTarget.left + 1) * TILE_SIZE_PX,
                height: TILE_SIZE_PX,
                scrollMargin: BORDER_PX,
              }}
              aria-hidden="true"
            />
          )}
          {deploymentArea && <DeploymentAreaLayer area={deploymentArea} tileSizePx={TILE_SIZE_PX} onDrop={onDeploymentDrop} />}

          {forces.map((forceUnits) => {
            const [strongest] = forceUnits;
            const isSelected = forceUnits.some((unit) => selectedUnitIds?.has(unit.id));
            const label = forceUnits.map((unit) => unit.label).join("; ");

            return (
              <button
                key={strongest.id}
                data-battle-unit-ids={forceUnits.map((unit) => unit.id).join(" ")}
                ref={forceUnits.some((unit) => unit.id === initialUnitId) ? initialUnitRef : undefined}
                type="button"
                className="absolute cursor-pointer border-0 bg-transparent p-0"
                style={{ left: strongest.x * TILE_SIZE_PX, top: strongest.y * TILE_SIZE_PX, width: TILE_SIZE_PX, height: TILE_SIZE_PX }}
                title={label}
                aria-label={label}
                aria-pressed={isSelected}
                onClick={onUnitClick && (() => onUnitClick(strongest.id))}>
                <ObservedForce
                  force={{
                    unitTemplateId: strongest.unitTemplateId,
                    healthyTroops: total(forceUnits, (unit) => unit.healthyTroops),
                    injuredTroops: total(forceUnits, (unit) => unit.injuredTroops),
                    initialStrength: total(forceUnits, (unit) => unit.initialStrength),
                  }}
                  unitInstanceCount={forceUnits.length}
                  isSelected={isSelected}
                  unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
                  hasFallbackImage
                />
              </button>
            );
          })}
        </div>
      </div>
      {showLegend && legendBiomes.length > 0 && <BattleMapLegend biomes={legendBiomes} textureIdPrefix={textureIdPrefix} />}
    </div>
  );
});

/** The Units on each tile, most healthy troops first. A tile holds one Force. */
function groupByTile(units: readonly BattleMapGridUnit[]): BattleMapGridUnit[][] {
  const unitsByTile = new Map<string, BattleMapGridUnit[]>();

  for (const unit of units) {
    const key = `${unit.x},${unit.y}`;
    unitsByTile.set(key, [...(unitsByTile.get(key) ?? []), unit]);
  }

  return [...unitsByTile.values()].map((tileUnits) => tileUnits.sort((a, b) => b.healthyTroops - a.healthyTroops || a.id - b.id));
}

function total(units: readonly BattleMapGridUnit[], amountOf: (unit: BattleMapGridUnit) => number): number {
  return units.reduce((sum, unit) => sum + amountOf(unit), 0);
}

export default BattleMapGrid;
