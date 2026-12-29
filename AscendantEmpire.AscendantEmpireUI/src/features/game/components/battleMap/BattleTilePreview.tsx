import { useId, useMemo } from "react";

import BiomeTextureLayer, { hasBiomeTexture } from "@/components/map/BiomeTextureLayer";
import FogLayer from "@/components/map/FogLayer";
import HeightNumbersLayer from "@/components/map/HeightNumbersLayer";
import HeightReliefLayer from "@/components/map/HeightReliefLayer";
import TreeLayer from "@/components/map/TreeLayer";
import type { BattleMapPosition, PlayerBattleMapTile } from "@/features/game/api/playerBattleMapApi";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";

/** The tile and those around it. */
const BLOCK_SIZE = 3;

export interface BattleTilePreviewProps {
  position: BattleMapPosition;
  tiles: readonly PlayerBattleMapTile[];
  biomes: readonly BattleMapBiome[];
  sizePx: number;
}

/** One battle map tile by itself, drawn as the grid draws it, with its height written on it. */
export default function BattleTilePreview({ position: { x, y }, tiles, biomes, sizePx }: BattleTilePreviewProps) {
  // Pattern ids are document-wide, and useId's colons are not safe inside url(#…).
  const textureIdPrefix = `tile-texture${useId().replace(/[^a-zA-Z0-9]/g, "")}`;

  // Slopes and cliffs come from the difference between neighbours, so the tiles around it are drawn too and then cropped off.
  const altitudes = useMemo(() => {
    const rows = Array.from({ length: BLOCK_SIZE }, () => new Array<number | null>(BLOCK_SIZE).fill(null));

    for (const tile of tiles) {
      if (Math.abs(tile.x - x) <= 1 && Math.abs(tile.y - y) <= 1) {
        rows[tile.y - y + 1][tile.x - x + 1] = tile.altitudeLevel;
      }
    }

    return rows;
  }, [tiles, x, y]);

  const tile = useMemo(() => tiles.find((candidate) => candidate.x === x && candidate.y === y), [tiles, x, y]);
  const biome = biomes.find((candidate) => candidate.battleMapBiomeType === tile?.battleMapBiomeTypeId);
  const isExplored = tile?.biomeTypeId != null;
  const block = { columns: BLOCK_SIZE, rows: BLOCK_SIZE, tileSizePx: sizePx };

  return (
    <div
      title={isExplored ? `${biome?.name ?? "(unknown biome)"}, height ${tile.altitudeLevel}` : "Unexplored"}
      className="relative overflow-hidden"
      style={{ width: sizePx, height: sizePx, background: biome?.mapEditorHtmlColor?.trim() || "rgba(0,0,0,0.03)" }}>
      <div className="absolute" style={{ left: -sizePx, top: -sizePx, width: BLOCK_SIZE * sizePx, height: BLOCK_SIZE * sizePx }}>
        <BiomeTextureLayer tiles={hasBiomeTexture(biome?.mapEditorIcon) ? [{ x: 1, y: 1, icon: biome.mapEditorIcon }] : []} idPrefix={textureIdPrefix} {...block} />
        <HeightReliefLayer altitudes={altitudes} tileSizePx={sizePx} />
        <TreeLayer trees={tile?.hasTree && tile.biomeTypeId != null ? [{ x: 1, y: 1, biomeType: tile.biomeTypeId }] : []} {...block} />
        <HeightNumbersLayer altitudes={altitudes.map((row, rowIndex) => row.map((altitude, column) => (rowIndex === 1 && column === 1 ? altitude : null)))} tileSizePx={sizePx} />
        <FogLayer tiles={isExplored ? [] : [{ x: 1, y: 1, state: "unexplored" }]} {...block} />
      </div>
    </div>
  );
}
