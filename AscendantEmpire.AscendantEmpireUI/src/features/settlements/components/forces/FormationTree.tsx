import type { DragEvent } from "react";
import { FaMinus, FaPlus, FaScissors } from "react-icons/fa6";

import { Tooltip } from "@/components/ui";

import HierarchyNodeCard from "./HierarchyNodeCard";
import { canCollapse, childPath, isBranchCollapsed, summariseChildren, withBranchCollapsed, type CollapseState, type HierarchyNode } from "./hierarchyTree";

/** What the player can do to a tree that is being divided. A piece is named by its node's `forceId`, and a part of it by its full size. */
export interface TreeEditing {
  onCut: (pieceId: number, size: number) => void;
  onDragStart: (pieceId: number, size: number) => void;
  onDragEnd: () => void;
}

export interface FormationTreeProps {
  root: HierarchyNode;
  /** The root's path, which sets the level its branch starts on. See `childPath`. */
  rootPath: string;
  /** Names the tree for a screen reader. */
  label: string;
  collapse: CollapseState;
  onCollapseChange: (collapse: CollapseState) => void;
  /** Absent for a tree that can only be looked at. */
  editing?: TreeEditing;
}

/** A Command or a Unit as a tree of its formations, with branches that fold. */
export default function FormationTree({ root, rootPath, label, collapse, onCollapseChange, editing }: FormationTreeProps) {
  return (
    <ul className="flex w-max min-w-full justify-center" aria-label={label}>
      <li>
        <TreeNode node={root} path={rootPath} pieceId={root.forceId} collapse={collapse} onCollapseChange={onCollapseChange} editing={editing} />
      </li>
    </ul>
  );
}

interface TreeNodeProps {
  node: HierarchyNode;
  path: string;
  /** The piece the node is, or lies inside. Undefined for the Command itself. */
  pieceId: number | undefined;
  collapse: CollapseState;
  onCollapseChange: (collapse: CollapseState) => void;
  editing: TreeEditing | undefined;
}

function TreeNode({ node, path, pieceId, collapse, onCollapseChange, editing }: TreeNodeProps) {
  const isCollapsed = canCollapse(node) && isBranchCollapsed(collapse, path);
  const shownChildren = isCollapsed ? [summariseChildren(node.children)] : node.children;
  // A collapsed branch's summary stands for several formations, so it cannot be cut or dragged as one.
  const childEditing = isCollapsed ? undefined : editing;

  return (
    <div className="flex flex-col items-center">
      {editing != null && pieceId != null ? (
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
          <span aria-hidden className="h-1 w-px bg-slate-400" />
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
              // Cutting out a Force's only Unit would leave the same Force again.
              const isWholeForce = child.forceId != null && node.children.length === 1;

              return (
                <li key={childPath(path, child, index)} className={`relative px-1 ${childEditing == null ? "pt-1.5" : "pt-5"}`}>
                  <Connector
                    isFirst={index === 0}
                    isLast={index === shownChildren.length - 1}
                    label={child.label}
                    onCut={childEditing == null || childPieceId == null || isWholeForce ? undefined : () => childEditing.onCut(childPieceId, child.size)}
                  />
                  <TreeNode
                    node={child}
                    path={childPath(path, child, index)}
                    pieceId={childPieceId}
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
  /** The child the line leads to. */
  label: string;
  /** Cuts the child out. Absent where the line is only a line. */
  onCut: (() => void) | undefined;
}

/** The line down into a child, and its share of the bar joining it to its siblings. */
function Connector({ isFirst, isLast, label, onCut }: ConnectorProps) {
  return (
    <>
      <span aria-hidden className={`absolute top-0 h-px bg-slate-400 ${isFirst ? "left-1/2" : "left-0"} ${isLast ? "right-1/2" : "right-0"}`} />
      {onCut == null ? (
        <span aria-hidden className="absolute left-1/2 top-0 h-1.5 w-px bg-slate-400" />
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
