import { createElement } from "react";

import { rankIcon, rankIconColourClass } from "@/components/game/rankIcons";
import ForceHealthBar from "@/features/map/components/ForceHealthBar";

import type { HierarchyNode } from "./hierarchyTree";

/** One node of a Command: an officer with their rank's icon, or a unit with its picture. Both have a name and strength, and a Unit in the field has a health bar. */
export default function HierarchyNodeCard({ node }: { node: HierarchyNode }) {
  const icon = node.officer == null ? null : rankIcon(node.officer.movementDomain, node.officer.level);

  return (
    <div className="flex min-w-14 flex-col items-center rounded-md border border-slate-300 bg-white p-1 text-center">
      {node.officer == null || icon == null
        ? null
        : createElement(icon, { "aria-hidden": true, className: `text-xl ${rankIconColourClass(node.officer.movementDomain)}` })}
      {node.health != null ? (
        <div className="flex w-14 justify-center" data-testid="unit-health">
          <ForceHealthBar {...node.health} />
        </div>
      ) : null}
      {node.imageSrc != null ? <img className="h-10 w-10 object-contain" alt="" src={node.imageSrc} draggable={false} /> : null}
      <span className="whitespace-pre text-xs font-semibold text-slate-800">{node.label}</span>
      <span className="text-[10px] text-slate-500">{node.troops.toLocaleString()}</span>
    </div>
  );
}
