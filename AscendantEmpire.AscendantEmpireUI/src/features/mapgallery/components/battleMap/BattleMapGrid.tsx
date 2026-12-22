import React from "react";
import HeightReliefLayer from "@/components/map/HeightReliefLayer";
import type { Biome } from "@/types/map/Biome";
import type { BattleMapPreview } from "../../api/battleMapPreviewApi";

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

export interface BattleMapGridProps {
  map: BattleMapPreview;
  biomes: Biome[];
  showNumbers: boolean;
}

/** A Battle Map as a grid of biome-coloured tiles, with its heights drawn over them. */
const BattleMapGrid = React.memo(function BattleMapGrid({ map, biomes, showNumbers }: BattleMapGridProps) {
  const biomeByType = React.useMemo(() => new Map(biomes.map((biome) => [biome.biomeType, biome])), [biomes]);

  const altitudes = React.useMemo(() => {
    const rows = Array.from({ length: map.size }, () => new Array<number>(map.size).fill(0));

    for (const tile of map.tiles) {
      rows[tile.y][tile.x] = tile.altitudeLevel;
    }

    return rows;
  }, [map]);

  // Placed by coordinate, so the drawing does not depend on the order the tiles arrive in.
  const tiles = React.useMemo(
    () =>
      map.tiles.map((tile) => {
        const biome = biomeByType.get(tile.biomeTypeId);

        return (
          <div
            key={`${tile.x},${tile.y}`}
            title={`(${tile.x}, ${tile.y}); ${biome?.name ?? "(unknown biome)"}, height ${tile.altitudeLevel}`}
            style={{
              gridColumn: tile.x + 1,
              gridRow: tile.y + 1,
              background: biome?.mapEditorHtmlColor?.trim() || "rgba(0,0,0,0.03)",
              border: "1px solid rgba(0,0,0,0.12)",
            }}
          />
        );
      }),
    [map, biomeByType],
  );

  return (
    <div style={CONTAINER_STYLE}>
      <div style={OVERLAY_LAYER_STYLE}>
        <div
          style={{
            display: "grid",
            gridTemplateColumns: `repeat(${map.size}, ${TILE_SIZE_PX}px)`,
            gridTemplateRows: `repeat(${map.size}, ${TILE_SIZE_PX}px)`,
          }}>
          {tiles}
        </div>

        <HeightReliefLayer altitudes={altitudes} tileSizePx={TILE_SIZE_PX} showNumbers={showNumbers} />

        <div style={GAMEPLAY_AREA_STYLE} aria-hidden="true" data-testid="gameplay-area" />
      </div>
    </div>
  );
});

export default BattleMapGrid;
