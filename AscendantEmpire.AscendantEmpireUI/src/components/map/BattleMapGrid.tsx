import React from "react";
import ObservedForce from "@/features/map/components/ObservedForce";
import type { Biome, BiomeType } from "@/types/map/Biome";
import FogLayer, { type FoggedTile } from "./FogLayer";
import HeightNumbersLayer from "./HeightNumbersLayer";
import HeightReliefLayer from "./HeightReliefLayer";
import TileOutlineLayer from "./TileOutlineLayer";
import TreeLayer from "./TreeLayer";

const TILE_SIZE_PX = 50;

const CONTAINER_STYLE: React.CSSProperties = { overflow: "auto", border: "1px solid rgba(0,0,0,0.125)" };
const OVERLAY_LAYER_STYLE: React.CSSProperties = { position: "relative", width: "fit-content" };

/** How many tiles on each side belong to the neighbouring campaign tiles. Matches `BORDER_WIDTH` in the server's `BattleMapGenerator`. */
const BORDER_TILES = 2;
const BORDER_PX = BORDER_TILES * TILE_SIZE_PX;

const GAMEPLAY_AREA_STYLE: React.CSSProperties = {
  position: "absolute",
  top: BORDER_PX,
  right: BORDER_PX,
  bottom: BORDER_PX,
  left: BORDER_PX,
  border: "3px solid #dc2626",
  pointerEvents: "none",
};

/** The z-index puts it above `.observed-force`, so a Unit on the tile doesn't hide it. */
const TILE_CIRCLE_STYLE: React.CSSProperties = {
  position: "absolute",
  width: TILE_SIZE_PX,
  height: TILE_SIZE_PX,
  boxSizing: "border-box",
  border: "4px solid #facc15",
  borderRadius: "50%",
  pointerEvents: "none",
  zIndex: 3,
};

const NO_UNITS: readonly BattleMapGridUnit[] = [];

/** A tile whose biome is null has not been explored, and nothing else about it is known either. */
export interface BattleMapGridTile {
  x: number;
  y: number;
  biomeTypeId: BiomeType | null;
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
  biomes: Biome[];
  showNumbers: boolean;
  /** Tiles in sight, as `"x,y"`. Omitted means there is no fog, as in the Map Editor. */
  watchedTileKeys?: ReadonlySet<string>;
  /** Tiles to draw a yellow line around, as `"x,y"`. */
  outlinedTileKeys?: ReadonlySet<string>;
  /** The tile to draw a yellow circle on. */
  circledTile?: { x: number; y: number } | null;
  units?: readonly BattleMapGridUnit[];
  selectedUnitIds?: ReadonlySet<number>;
  /** The Unit to scroll to when the grid first appears. */
  initialUnitId?: number | null;
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  onTileClick?: (x: number, y: number) => void;
  onUnitClick?: (unitId: number) => void;
}

/** A Battle Map as a grid of biome-coloured tiles, with its heights and trees drawn over them, then any fog, then any Units. */
const BattleMapGrid = React.memo(function BattleMapGrid({
  size,
  tiles,
  biomes,
  showNumbers,
  watchedTileKeys,
  outlinedTileKeys,
  circledTile,
  units = NO_UNITS,
  selectedUnitIds,
  initialUnitId,
  unitImageSrcByUnitTemplateId,
  onTileClick,
  onUnitClick,
}: BattleMapGridProps) {
  const initialUnitRef = React.useRef<HTMLButtonElement>(null);

  // Optional-called because jsdom doesn't implement scrollIntoView.
  React.useEffect(() => {
    initialUnitRef.current?.scrollIntoView?.({ block: "center", inline: "center" });
  }, []);

  const biomeByType = React.useMemo(() => new Map(biomes.map((biome) => [biome.biomeType, biome])), [biomes]);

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

  // Placed by coordinate, so the drawing does not depend on the order the tiles arrive in.
  const tileElements = React.useMemo(
    () =>
      tiles.map((tile) => {
        const biome = tile.biomeTypeId == null ? undefined : biomeByType.get(tile.biomeTypeId);
        const description = tile.biomeTypeId == null ? "Unexplored" : `${biome?.name ?? "(unknown biome)"}, height ${tile.altitudeLevel}`;

        return (
          <div
            key={`${tile.x},${tile.y}`}
            title={`(${tile.x}, ${tile.y}); ${description}`}
            onClick={onTileClick && (() => onTileClick(tile.x, tile.y))}
            style={{
              gridColumn: tile.x + 1,
              gridRow: tile.y + 1,
              background: biome?.mapEditorHtmlColor?.trim() || "rgba(0,0,0,0.03)",
              border: "1px solid rgba(0,0,0,0.12)",
            }}
          />
        );
      }),
    [tiles, biomeByType, onTileClick],
  );

  return (
    <div style={CONTAINER_STYLE}>
      <div style={OVERLAY_LAYER_STYLE}>
        <div
          style={{
            display: "grid",
            gridTemplateColumns: `repeat(${size}, ${TILE_SIZE_PX}px)`,
            gridTemplateRows: `repeat(${size}, ${TILE_SIZE_PX}px)`,
          }}>
          {tileElements}
        </div>

        <HeightReliefLayer altitudes={altitudes} tileSizePx={TILE_SIZE_PX} />
        <TreeLayer trees={trees} columns={size} rows={size} tileSizePx={TILE_SIZE_PX} />
        {showNumbers && <HeightNumbersLayer altitudes={altitudes} tileSizePx={TILE_SIZE_PX} />}
        {watchedTileKeys != null && <FogLayer tiles={foggedTiles} columns={size} rows={size} tileSizePx={TILE_SIZE_PX} />}

        <div style={GAMEPLAY_AREA_STYLE} aria-hidden="true" data-testid="gameplay-area" />
        {outlinedTileKeys != null && <TileOutlineLayer tileKeys={outlinedTileKeys} columns={size} rows={size} tileSizePx={TILE_SIZE_PX} />}

        {units.map((unit) => {
          const isSelected = selectedUnitIds?.has(unit.id) ?? false;

          return (
            <button
              key={unit.id}
              ref={unit.id === initialUnitId ? initialUnitRef : undefined}
              type="button"
              className="absolute cursor-pointer border-0 bg-transparent p-0"
              style={{ left: unit.x * TILE_SIZE_PX, top: unit.y * TILE_SIZE_PX, width: TILE_SIZE_PX, height: TILE_SIZE_PX }}
              title={unit.label}
              aria-label={unit.label}
              aria-pressed={isSelected}
              onClick={onUnitClick && (() => onUnitClick(unit.id))}>
              <ObservedForce
                force={unit}
                unitInstanceCount={1}
                isSelected={isSelected}
                unitImageSrcByUnitTemplateId={unitImageSrcByUnitTemplateId}
                hasFallbackImage
              />
            </button>
          );
        })}

        {circledTile != null && (
          <div
            style={{ ...TILE_CIRCLE_STYLE, left: circledTile.x * TILE_SIZE_PX, top: circledTile.y * TILE_SIZE_PX }}
            aria-hidden="true"
            data-testid="tile-circle"
          />
        )}
      </div>
    </div>
  );
});

export default BattleMapGrid;
