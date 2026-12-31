import { useState, type DragEvent } from "react";
import type { TileBlock } from "./deploymentArea";

export interface DeploymentAreaLayerProps {
  area: TileBlock;
  tileSizePx: number;
  /** Given only while a Force is dragged. Clicks pass through to the map without it. */
  onDrop?: (x: number, y: number) => void;
}

/** A faint green rectangle over the tiles a Force can be dropped on, with the tile under a dragged one marked more strongly. A Unit drawn above it keeps its tile from taking a drop. */
export default function DeploymentAreaLayer({ area, tileSizePx, onDrop }: DeploymentAreaLayerProps) {
  const [targetIndex, setTargetIndex] = useState<number | null>(null);

  const columns = area.right - area.left + 1;
  const rows = area.bottom - area.top + 1;

  const handleDragOver = (event: DragEvent, index: number) => {
    event.preventDefault();
    event.dataTransfer.dropEffect = "move";
    setTargetIndex(index);
  };

  return (
    <div
      className={`absolute grid bg-green-500/10 outline-2 -outline-offset-2 outline-green-600/50 ${onDrop ? "" : "pointer-events-none"}`}
      style={{
        left: area.left * tileSizePx,
        top: area.top * tileSizePx,
        gridTemplateColumns: `repeat(${columns}, ${tileSizePx}px)`,
        gridTemplateRows: `repeat(${rows}, ${tileSizePx}px)`,
      }}
      data-testid="deployment-area">
      {Array.from({ length: columns * rows }, (_, index) => {
        const x = area.left + (index % columns);
        const y = area.top + Math.floor(index / columns);
        const isTarget = index === targetIndex;

        return (
          <div
            key={index}
            className={isTarget ? "bg-green-500/25 outline-3 -outline-offset-3 outline-green-600" : undefined}
            data-testid={`deployment-tile-${x}-${y}`}
            data-drop-target={isTarget}
            onDragOver={(event) => handleDragOver(event, index)}
            // The next tile may already have taken over.
            onDragLeave={() => setTargetIndex((current) => (current === index ? null : current))}
            onDrop={(event) => {
              event.preventDefault();
              setTargetIndex(null);
              onDrop?.(x, y);
            }}
          />
        );
      })}
    </div>
  );
}
