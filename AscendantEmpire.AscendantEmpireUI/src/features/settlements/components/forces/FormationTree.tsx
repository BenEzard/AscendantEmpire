import type { DragEvent } from "react";
import { FaMinus, FaPlus, FaScissors } from "react-icons/fa6";

import { Tooltip } from "@/components/ui";

import HierarchyNodeCard from "./HierarchyNodeCard";
import {
  COMMAND_PATH,
  canCollapse,
  childPath,
  isBranchCollapsed,
  summariseChildren,
  withBranchCollapsed,
  type CollapseState,
  type HierarchyNode,
} from "./hierarchyTree";

/** What the player can do to a tree that is being divided. A piece is named by its node's `forceId`, and a part of it by its full size. */
export interface TreeEditing {
  onCut: (pieceId: number, size: number) => void;
  onDragStart: (pieceId: number, size: number) => void;
  onDragEnd: () => void;
}

export interface FormationTreeProps {
  root: HierarchyNode;
  /** Names the tree for a screen reader. */
  label: string;
  collapse: CollapseState;
  onCollapseChange: (collapse: CollapseState) => void;
  /** Absent for a tree that can only be looked at. */
  editing?: TreeEditing;
}

/** A Command as a tree of its officers and the formations they lead, with branches that fold. */
export default function FormationTree({ root, label, collapse, onCollapseChange, editing }: FormationTreeProps) {
  return (
    <ul className="flex w-max min-w-full justify-center" aria-label={label}>
      <li>
        <TreeNode
          node={root}
          path={COMMAND_PATH}
          pieceId={root.forceId}
          wholeSize={root.size}
          collapse={collapse}
          onCollapseChange={onCollapseChange}
          editing={editing}
        />
      </li>
    </ul>
  );
}

interface TreeNodeProps {
  node: HierarchyNode;
  path: string;
  /** The piece the node is, or lies inside. Undefined for an officer. */
  pieceId: number | undefined;
  /** The full size of the whole tree. */
  wholeSize: number;
  collapse: CollapseState;
  onCollapseChange: (collapse: CollapseState) => void;
  editing: TreeEditing | undefined;
}

function TreeNode({ node, path, pieceId, wholeSize, collapse, onCollapseChange, editing }: TreeNodeProps) {
  const isCollapsed = canCollapse(node) && isBranchCollapsed(collapse, path, node);
  const shownChildren = isCollapsed ? [summariseChildren(node.children)] : node.children;
  // A collapsed branch's summary stands for several formations, so it cannot be cut or dragged as one.
  const childEditing = isCollapsed ? undefined : editing;
  // With nobody above them, the line between Units is only there to be cut.
  const hasConnectors = !node.isHeadless || (childEditing != null && node.children.length > 1);

  return (
    <div className="flex flex-col items-center">
      {node.isHeadless ? null : editing != null && pieceId != null && !node.isFixed ? (
        <div
          className="cursor-grab active:cursor-grabbing"
          draggable
          onDragStart={(event: DragEvent) => {
            // Firefox starts no drag without a payload.
            event.dataTransfer.setData("text/plain", node.label);
            event.dataTransfer.effectAllowed = "move";
            editing.onDragStart(pieceId, node.size);
          }}
          onDragEnd={editing.onDragEnd}>
          <HierarchyNodeCard node={node} />
        </div>
      ) : (
        <HierarchyNodeCard node={node} />
      )}
      {shownChildren.length > 0 ? (
        <>
          {node.isHeadless ? null : <span aria-hidden className="h-1 w-px bg-slate-400" />}
          {canCollapse(node) ? (
            <BranchToggle
              label={node.label}
              isCollapsed={isCollapsed}
              onClick={() => onCollapseChange(withBranchCollapsed(collapse, path, !isCollapsed))}
            />
          ) : null}
          <ul className="flex items-start">
            {shownChildren.map((child, index) => {
              const childPieceId = child.forceId ?? pieceId;
              // Cutting out everything would leave the same Force again.
              const canCut = childEditing != null && childPieceId != null && !child.isFixed && child.size < wholeSize;

              return (
                <li key={childPath(path, child, index)} className={`relative px-1 ${!hasConnectors ? "" : childEditing == null ? "pt-1.5" : "pt-5"}`}>
                  {hasConnectors ? (
                    <Connector
                      isFirst={index === 0}
                      isLast={index === shownChildren.length - 1}
                      isLong={childEditing != null}
                      label={child.label}
                      onCut={canCut ? () => childEditing.onCut(childPieceId, child.size) : undefined}
                    />
                  ) : null}
                  <TreeNode
                    node={child}
                    path={childPath(path, child, index)}
                    pieceId={childPieceId}
                    wholeSize={wholeSize}
                    collapse={collapse}
                    onCollapseChange={onCollapseChange}
                    editing={childEditing}
                  />
                </li>
              );
            })}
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

interface ConnectorProps {
  isFirst: boolean;
  isLast: boolean;
  /** True where the row leaves room for lines that can be cut, which one that cannot must still cross. */
  isLong: boolean;
  /** The child the line leads to. */
  label: string;
  /** Cuts the child out. Absent where the line is only a line. */
  onCut: (() => void) | undefined;
}

/** The line down into a child, and its share of the bar joining it to its siblings. */
function Connector({ isFirst, isLast, isLong, label, onCut }: ConnectorProps) {
  return (
    <>
      <span aria-hidden className={`absolute top-0 h-px bg-slate-400 ${isFirst ? "left-1/2" : "left-0"} ${isLast ? "right-1/2" : "right-0"}`} />
      {onCut == null ? (
        <span aria-hidden className={`absolute left-1/2 top-0 w-px bg-slate-400 ${isLong ? "h-5" : "h-1.5"}`} />
      ) : (
        <button
          type="button"
          className="group/cut absolute left-1/2 top-0 flex h-5 w-6 -translate-x-1/2 cursor-pointer items-center justify-center rounded-sm focus:outline-none"
          aria-label={`Cut out ${label}`}
          title="Cut here"
          onClick={onCut}>
          <span
            aria-hidden
            className="absolute inset-y-0 left-1/2 border-l border-slate-400 group-hover/cut:border-dashed group-hover/cut:border-rose-500 group-focus-visible/cut:border-dashed group-focus-visible/cut:border-rose-500"
          />
          <FaScissors aria-hidden className="relative text-[10px] text-transparent group-hover/cut:text-rose-500 group-focus-visible/cut:text-rose-500" />
        </button>
      )}
    </>
  );
}
