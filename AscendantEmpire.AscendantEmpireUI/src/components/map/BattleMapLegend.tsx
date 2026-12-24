import React from "react";
import { FaChevronLeft, FaChevronRight } from "react-icons/fa6";

import Button from "@/components/ui/Button";
import type { BattleMapBiome } from "@/types/map/BattleMapBiome";
import { biomeTextureFill, hasBiomeTexture } from "./BiomeTextureLayer";

const SWATCH_SIZE_PX = 24;

export interface BattleMapLegendProps {
  /** The biomes on the map's explored tiles, in the order to list them. */
  biomes: readonly BattleMapBiome[];
  /** The prefix of the texture pattern ids the map's texture layer defines. */
  textureIdPrefix: string;
  /** False when the caller shows and hides the legend itself, so it has no button of its own and is always open. */
  isCollapsible?: boolean;
}

/** A panel naming each biome on the map beside its colour and texture, so players can learn to read the ground. */
const BattleMapLegend = React.memo(function BattleMapLegend({ biomes, textureIdPrefix, isCollapsible = true }: BattleMapLegendProps) {
  const [isExpanded, setIsExpanded] = React.useState(true);
  const listId = React.useId();
  const isOpen = !isCollapsible || isExpanded;

  return (
    <aside className="sticky top-0 shrink-0 self-start rounded border border-slate-200 bg-white p-2 text-sm text-slate-800" aria-label="Battle map legend">
      {isCollapsible ? (
        <Button variant="outline-secondary" aria-expanded={isOpen} aria-controls={listId} onClick={() => setIsExpanded((expanded) => !expanded)}>
          {isOpen ? <FaChevronRight aria-hidden /> : <FaChevronLeft aria-hidden />} Legend
        </Button>
      ) : (
        <span className="font-semibold">Legend</span>
      )}
      {isOpen && (
        <ul id={listId} className="m-0 mt-2 list-none space-y-1 p-0" aria-label="Biomes on this map">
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
      )}
    </aside>
  );
});

export default BattleMapLegend;
