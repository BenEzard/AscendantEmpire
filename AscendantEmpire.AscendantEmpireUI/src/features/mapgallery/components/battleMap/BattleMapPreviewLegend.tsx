import React from "react";

import { biomeTextureFill, hasBiomeTexture } from "@/components/map/BiomeTextureLayer";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";

const SWATCH_SIZE_PX = 24;

export interface BattleMapPreviewLegendProps {
  /** The biomes on the map, in the order to list them. */
  biomes: readonly BattleMapBiome[];
  /** The prefix of the texture pattern ids the map's texture layer defines. */
  textureIdPrefix: string;
}

/** A panel naming each biome on the previewed map beside its colour and texture. */
const BattleMapPreviewLegend = React.memo(function BattleMapPreviewLegend({ biomes, textureIdPrefix }: BattleMapPreviewLegendProps) {
  return (
    <aside className="sticky top-0 shrink-0 self-start rounded border border-slate-200 bg-white p-2 text-sm text-slate-800" aria-label="Battle map legend">
      <span className="font-semibold">Legend</span>
      <ul className="m-0 mt-2 list-none space-y-1 p-0" aria-label="Biomes on this map">
        {biomes.map((biome) => (
          <li key={biome.battleMapBiomeType} className="flex items-center gap-2">
            <svg width={SWATCH_SIZE_PX} height={SWATCH_SIZE_PX} aria-hidden="true" className="shrink-0">
              <rect width={SWATCH_SIZE_PX} height={SWATCH_SIZE_PX} fill={biome.mapEditorHtmlColor} stroke="rgba(0,0,0,0.25)" />
              {hasBiomeTexture(biome.mapEditorIcon) && (
                <rect
                  width={SWATCH_SIZE_PX}
                  height={SWATCH_SIZE_PX}
                  fill={biomeTextureFill(textureIdPrefix, biome.mapEditorIcon)}
                  data-texture={biome.mapEditorIcon}
                />
              )}
            </svg>
            <span className="whitespace-nowrap text-slate-800">{biome.name}</span>
          </li>
        ))}
      </ul>
    </aside>
  );
});

export default BattleMapPreviewLegend;
