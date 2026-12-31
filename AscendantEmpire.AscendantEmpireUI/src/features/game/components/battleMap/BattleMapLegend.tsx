import React from "react";

import BiomeTextureLayer, { hasBiomeTexture } from "@/components/map/BiomeTextureLayer";
import type { BattleMapBiome, BattleMapBiomeType } from "@/types/map/BattleMapBiome";

const SWATCH_SIZE_PX = 24;

export interface BattleMapLegendProps {
  /** The map's tiles. A null biome has not been explored. */
  tiles: readonly { battleMapBiomeTypeId: BattleMapBiomeType | null }[];
  /** The Battle Map Biome catalogue, in the order to list them. */
  biomes: readonly BattleMapBiome[];
}

/** Names each biome on the map's explored tiles beside its colour and texture, so players can learn to read the ground. */
const BattleMapLegend = React.memo(function BattleMapLegend({ tiles, biomes }: BattleMapLegendProps) {
  // Pattern ids are document-wide, and useId's colons are not safe inside url(#…).
  const textureIdPrefix = `legend-texture${React.useId().replace(/[^a-zA-Z0-9]/g, "")}`;

  const presentTypes = new Set(tiles.map((tile) => tile.battleMapBiomeTypeId));
  const presentBiomes = biomes.filter((biome) => presentTypes.has(biome.battleMapBiomeType));

  if (presentBiomes.length === 0) {
    return <div className="p-2 text-sm text-slate-800">No ground explored.</div>;
  }

  return (
    <ul className="m-0 list-none space-y-1 p-2 text-sm text-slate-800" aria-label="Biomes on this map">
      {presentBiomes.map(({ battleMapBiomeType, name, mapEditorHtmlColor, mapEditorIcon }) => (
        <li key={battleMapBiomeType} className="flex items-center gap-2">
          <div
            className="relative shrink-0 overflow-hidden border border-black/25"
            style={{ width: SWATCH_SIZE_PX, height: SWATCH_SIZE_PX, background: mapEditorHtmlColor }}
            aria-hidden="true">
            {hasBiomeTexture(mapEditorIcon) && (
              <BiomeTextureLayer
                tiles={[{ x: 0, y: 0, icon: mapEditorIcon }]}
                columns={1}
                rows={1}
                tileSizePx={SWATCH_SIZE_PX}
                idPrefix={`${textureIdPrefix}-${battleMapBiomeType}`}
              />
            )}
          </div>
          <span>{name}</span>
        </li>
      ))}
    </ul>
  );
});

export default BattleMapLegend;
