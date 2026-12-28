import React from "react";

import { BATTLE_MAP_BORDER_TILES } from "@/components/map/battleMapBorder";
import BiomeTextureLayer, { hasBiomeTexture, type TexturedTile } from "@/components/map/BiomeTextureLayer";
import HeightNumbersLayer from "@/components/map/HeightNumbersLayer";
import HeightReliefLayer from "@/components/map/HeightReliefLayer";
import TileDotsLayer from "@/components/map/TileDotsLayer";
import TileOutlineLayer from "@/components/map/TileOutlineLayer";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import type { BattleMapPreviewTile } from "../../api/battleMapPreviewApi";
import BattleMapPreviewLegend from "./BattleMapPreviewLegend";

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

const TILE_CIRCLE_STYLE: React.CSSProperties = {
  position: "absolute",
  width: TILE_SIZE_PX,
  height: TILE_SIZE_PX,
  boxSizing: "border-box",
  border: "4px solid #facc15",
  borderRadius: "50%",
  pointerEvents: "none",
};

export interface BattleMapPreviewGridProps {
  size: number;
  tiles: readonly BattleMapPreviewTile[];
  /** The Battle Map Biome catalogue. */
  biomes: readonly BattleMapBiome[];
  showNumbers: boolean;
  showLegend: boolean;
  /** The tile to draw a yellow circle on. */
  circledTile?: { x: number; y: number };
  /** The tiles in sight, as `"x,y"`: each gets a yellow dot, with a yellow line around them all. */
  seenTileKeys?:ReadonlySet<string>;
  onTileClick: (x: number, y: number) => void;
}

/** A generated Battle Map in the Map Editor: biome-coloured, textured tiles with their heights over them, and a legend beside them. */
const BattleMapPreviewGrid = React.memo(function BattleMapPreviewGrid({
  size,
  tiles,
  biomes,
  showNumbers,
  showLegend,
  circledTile,
  seenTileKeys,
  onTileClick,
}: BattleMapPreviewGridProps) {
  // Pattern ids are document-wide, so each grid gets its own; useId's colons are not safe inside url(#…).
  const textureIdPrefix = `biome-texture${React.useId().replace(/[^a-zA-Z0-9]/g, "")}`;

  const biomeByType = React.useMemo(() => new Map(biomes.map((biome) => [biome.battleMapBiomeType, biome])), [biomes]);

  const texturedTiles = React.useMemo(
    () =>
      tiles.flatMap<TexturedTile>((tile) => {
        const icon = biomeByType.get(tile.battleMapBiomeTypeId)?.mapEditorIcon;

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

  // Placed by coordinate, so the drawing does not depend on the order the tiles arrive in.
  const tileElements = React.useMemo(
    () =>
      tiles.map((tile) => {
        const biome = biomeByType.get(tile.battleMapBiomeTypeId);

        return (
          <div
            key={`${tile.x},${tile.y}`}
            title={`(${tile.x}, ${tile.y}); ${biome?.name ?? "(unknown biome)"}, height ${tile.altitudeLevel}`}
            onClick={() => onTileClick(tile.x, tile.y)}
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
    <div className="flex items-start gap-3">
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

          <BiomeTextureLayer tiles={texturedTiles} columns={size} rows={size} tileSizePx={TILE_SIZE_PX} idPrefix={textureIdPrefix} />
          <HeightReliefLayer altitudes={altitudes} tileSizePx={TILE_SIZE_PX} />
          {showNumbers && <HeightNumbersLayer altitudes={altitudes} tileSizePx={TILE_SIZE_PX} />}

          <div style={GAMEPLAY_AREA_STYLE} aria-hidden="true" data-testid="gameplay-area" />

          {seenTileKeys != null && (
            <>
              <TileDotsLayer tileKeys={seenTileKeys} columns={size} rows={size} tileSizePx={TILE_SIZE_PX} />
              <TileOutlineLayer tileKeys={seenTileKeys} columns={size} rows={size} tileSizePx={TILE_SIZE_PX} />
            </>
          )}

          {circledTile != null && (
            <div
              style={{ ...TILE_CIRCLE_STYLE, left: circledTile.x * TILE_SIZE_PX, top: circledTile.y * TILE_SIZE_PX }}
              aria-hidden="true"
              data-testid="tile-circle"
            />
          )}
        </div>
      </div>
      {showLegend && legendBiomes.length > 0 && <BattleMapPreviewLegend biomes={legendBiomes} textureIdPrefix={textureIdPrefix} />}
    </div>
  );
});

export default BattleMapPreviewGrid;
