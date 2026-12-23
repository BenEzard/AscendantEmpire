import React from "react";
import type { IconType } from "react-icons";
import { BsTreeFill } from "react-icons/bs";
import { FaTree } from "react-icons/fa6";
import { PiTreePalmFill } from "react-icons/pi";

import type { BiomeType } from "@/types/map/Biome";

const LAYER_STYLE: React.CSSProperties = { position: "absolute", left: 0, top: 0, pointerEvents: "none" };

/** How much of its tile a tree fills. */
const TREE_SCALE = 0.6;

const TREE_ICONS: Partial<Record<BiomeType, { icon: IconType; colour: string }>> = {
  Forest: { icon: FaTree, colour: "#14532d" },
  Jungle: { icon: PiTreePalmFill, colour: "#166534" },
  Woodland: { icon: BsTreeFill, colour: "#3f6212" },
  Grassland: { icon: BsTreeFill, colour: "#4d7c0f" },
  Tundra: { icon: FaTree, colour: "#2f4f3a" },
  Arid: { icon: PiTreePalmFill, colour: "#65712b" },
};

export interface StandingTree {
  x: number;
  y: number;
  /** The biome of the tile it stands on, which decides the kind of tree. */
  biomeType: BiomeType;
}

export interface TreeLayerProps {
  trees: readonly StandingTree[];
  columns: number;
  rows: number;
  tileSizePx: number;
}

/**
 * Draws the trees standing on a tile grid over it.
 *
 * Only draws the trees it is given: the server decides where they stand. It never takes a pointer event from the tiles underneath.
 */
const TreeLayer = React.memo(function TreeLayer({ trees, columns, rows, tileSizePx }: TreeLayerProps) {
  const size = tileSizePx * TREE_SCALE;
  const inset = (tileSizePx - size) / 2;

  return (
    <svg style={LAYER_STYLE} width={columns * tileSizePx} height={rows * tileSizePx} aria-hidden="true" data-testid="tree-layer">
      {trees.map((tree) => {
        const drawing = TREE_ICONS[tree.biomeType];

        if (!drawing) {
          return null;
        }

        const Icon = drawing.icon;

        return (
          <Icon
            key={`${tree.x},${tree.y}`}
            x={tree.x * tileSizePx + inset}
            y={tree.y * tileSizePx + inset}
            size={size}
            color={drawing.colour}
            data-tree={tree.biomeType}
          />
        );
      })}
    </svg>
  );
});

export default TreeLayer;
