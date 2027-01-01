import { useMemo } from "react";

import ForceSummary from "./ForceSummary";
import FormationTree from "./FormationTree";
import LevelToggles from "./LevelToggles";
import type { RanksInUse } from "./commandTroopLimit";
import { buildCommandTree, buildForceNode, collapsibleLevels, withLevelCollapsed, type CollapseState, type HierarchyForce } from "./hierarchyTree";
import { buildOfficerChain } from "./officerChain";

export interface HierarchyPanelProps {
  /** The Forces the Command is built from, in the order they were brought over from Recruitment Options. The same unit may appear more than once. */
  forces: readonly HierarchyForce[];
  /** The player's officer ranks, which decide the officers the Command will have. */
  ranks: RanksInUse;
  onRemoveForce: (forceId: number) => void;
  /** True while the Command is being sent, when its Forces can no longer be removed. */
  isLocked: boolean;
  collapse: CollapseState;
  onCollapseChange: (collapse: CollapseState) => void;
}

/** The Command being recruited: a row of its Forces, over a tree of its officers and the formations they lead, with buttons to fold each level. */
export default function HierarchyPanel({ forces, ranks, onRemoveForce, isLocked, collapse, onCollapseChange }: HierarchyPanelProps) {
  const tree = useMemo(() => buildCommandTree(forces, buildOfficerChain(forces, ranks)), [forces, ranks]);
  const wholeForces = useMemo(() => forces.map(buildForceNode), [forces]);
  const levels = useMemo(() => collapsibleLevels(tree, collapse), [tree, collapse]);

  if (forces.length === 0) {
    return <p className="p-4 text-center text-sm text-slate-500">Select a unit in Recruitment Options to build its hierarchy here.</p>;
  }

  return (
    <div className="flex h-full flex-col">
      <ForceSummary forces={wholeForces} onRemove={onRemoveForce} isLocked={isLocked} />
      <div className="relative min-h-0 flex-1">
        <LevelToggles levels={levels} onSetCollapsed={(level, isCollapsed) => onCollapseChange(withLevelCollapsed(collapse, level, isCollapsed))} />
        <div className="h-full overflow-auto pt-3">
          {/* The padding lets a tree wider than the panel scroll clear of the level buttons floating over it. */}
          <div className="w-max min-w-full px-32">
            <FormationTree root={tree} label="Command hierarchy" collapse={collapse} onCollapseChange={onCollapseChange} />
          </div>
        </div>
      </div>
    </div>
  );
}
