import { Button } from "@/components/ui";

import type { HierarchyLevel } from "./hierarchyTree";

export interface LevelTogglesProps {
  levels: readonly HierarchyLevel[];
  onSetCollapsed: (level: number, isCollapsed: boolean) => void;
}

/** A button for each level of the tree, collapsing or expanding every branch leading to it at once. Floats down the left of its nearest positioned ancestor. */
export default function LevelToggles({ levels, onSetCollapsed }: LevelTogglesProps) {
  if (levels.length === 0) {
    return null;
  }

  return (
    <div className="absolute left-0 top-3 z-10 flex flex-col gap-1 rounded-md bg-white" role="group" aria-label="Hierarchy levels">
      {levels.map(({ level, isCollapsed, isHidden }) => (
        <Button
          key={level}
          variant="outline-secondary"
          className="!px-2 !py-1 !text-xs"
          disabled={isHidden}
          onClick={() => onSetCollapsed(level, !isCollapsed)}>
          {isCollapsed ? "Expand" : "Collapse"} Level {level}
        </Button>
      ))}
    </div>
  );
}
