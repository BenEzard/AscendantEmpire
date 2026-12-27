import { useMemo } from "react";
import { FaMinus, FaPlus } from "react-icons/fa6";

import { Tooltip } from "@/components/ui";

import ForceSummary from "./ForceSummary";
import HierarchyNodeCard from "./HierarchyNodeCard";
import LevelToggles from "./LevelToggles";
import {
  COMMAND_PATH,
  buildCommandTree,
  canCollapse,
  childPath,
  collapsibleLevels,
  isBranchCollapsed,
  summariseChildren,
  withBranchCollapsed,
  withLevelCollapsed,
  type CollapseState,
  type HierarchyForce,
  type HierarchyNode,
} from "./hierarchyTree";

export interface HierarchyPanelProps {
  /** The Forces the Command is built from, in the order they were brought over from Recruitment Options. The same unit may appear more than once. */
  forces: readonly HierarchyForce[];
  onRemoveForce: (forceId: number) => void;
  /** True while the Command is being sent, when its Forces can no longer be removed. */
  isLocked: boolean;
  collapse: CollapseState;
  onCollapseChange: (collapse: CollapseState) => void;
}

/** The Command being recruited: a row of its Forces, over a tree of their formations as the player's Military Organisation divides them, with buttons to fold each level. */
export default function HierarchyPanel({ forces, onRemoveForce, isLocked, collapse,onCollapseChange }: HierarchyPanelProps) {
  const tree = useMemo(() => buildCommandTree(forces), [forces]);
  const levels = useMemo(() => collapsibleLevels(tree, collapse), [tree, collapse]);

  if (forces.length === 0) {
    return <p className="p-4 text-center text-sm text-slate-500">Select a unit in Recruitment Options to build its hierarchy here.</p>;
  }

  return (
    <div className="flex h-full flex-col">
      <ForceSummary forces={tree.children} onRemove={onRemoveForce} isLocked={isLocked} />
      <div className="relative min-h-0 flex-1">
        <LevelToggles levels={levels} onSetCollapsed={(level, isCollapsed) => onCollapseChange(withLevelCollapsed(collapse, level, isCollapsed))} />
        <div className="h-full overflow-auto pt-3">
          {/* Centred while narrower than the panel. The padding lets a wider tree scroll clear of the level buttons floating over it. */}
          <ul className="flex w-max min-w-full justify-center px-32" aria-label="Command hierarchy">
            <li>
              <TreeNode node={tree} path={COMMAND_PATH} collapse={collapse} onCollapseChange={onCollapseChange} />
            </li>
          </ul>
        </div>
      </div>
    </div>
  );
}

interface TreeNodeProps {
  node: HierarchyNode;
  path: string;
  collapse: CollapseState;
  onCollapseChange: (collapse: CollapseState) => void;
}

function TreeNode({ node, path, collapse, onCollapseChange }: TreeNodeProps) {
  const isCollapsed = canCollapse(node) && isBranchCollapsed(collapse, path);
  const shownChildren = isCollapsed ? [summariseChildren(node.children)] : node.children;

  return (
    <div className="flex flex-col items-center">
      <HierarchyNodeCard node={node} />
      {shownChildren.length > 0 ? (
        <>
          <span aria-hidden className="h-1 w-px bg-slate-400" />
          {canCollapse(node) ? (
            <BranchToggle
              label={node.label}
              isCollapsed={isCollapsed}
              onClick={() => onCollapseChange(withBranchCollapsed(collapse, path, !isCollapsed))}
            />
          ) : null}
          <ul className="flex items-start">
            {shownChildren.map((child, index) => (
              <li key={childPath(path, child, index)} className="relative px-1 pt-1.5">
                <Connector isFirst={index === 0} isLast={index === shownChildren.length - 1} />
                <TreeNode node={child} path={childPath(path, child, index)} collapse={collapse} onCollapseChange={onCollapseChange} />
              </li>
            ))}
          </ul>
        </>
      ) : null}
    </div>
  );
}

/** Sits on the junction it folds. */
function BranchToggle({ label, isCollapsed, onClick }: { label: string; isCollapsed: boolean; onClick: () => void }) {
  return (
    <Tooltip content={isCollapsed ? "Expand" : "Collapse"}>
      <button
        type="button"
        className="flex h-4 w-4 items-center justify-center rounded-full border border-slate-400 bg-white text-slate-600 hover:bg-slate-200 focus:outline-none focus-visible:ring-2 focus-visible:ring-slate-400"
        aria-expanded={!isCollapsed}
        aria-label={`${label} branch`}
        onClick={onClick}>
        {isCollapsed ? <FaPlus aria-hidden size={8} /> : <FaMinus aria-hidden size={8} />}
      </button>
    </Tooltip>
  );
}

/** The line down into a child, and its share of the bar joining it to its siblings. */
function Connector({ isFirst, isLast }: { isFirst: boolean; isLast: boolean }) {
  return (
    <>
      <span aria-hidden className={`absolute top-0 h-px bg-slate-400 ${isFirst ? "left-1/2" : "left-0"} ${isLast ? "right-1/2" : "right-0"}`} />
      <span aria-hidden className="absolute left-1/2 top-0 h-1.5 w-px bg-slate-400" />
    </>
  );
}
