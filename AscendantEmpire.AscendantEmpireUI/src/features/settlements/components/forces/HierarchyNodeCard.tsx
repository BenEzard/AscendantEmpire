import { createElement } from "react";

import { rankIcon, rankIconColourClass } from "@/components/game/rankIcons";
import { Tooltip } from "@/components/ui";
import ForceHealthBar from "@/features/map/components/ForceHealthBar";

import type { HierarchyNode } from "./hierarchyTree";
import type { OfficerLine } from "./officerChain";

/** One node of a Command: its unit, name and strength, under its officers for the Command itself, and a health bar for a Unit in the field. */
export default function HierarchyNodeCard({ node }: { node: HierarchyNode }) {
  return (
    <div className="flex min-w-14 flex-col items-center rounded-md border border-slate-300 bg-white p-1 text-center">
      {node.officers?.map((line) => <RankLine key={line.level} line={line} />)}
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

function RankLine({ line: { movementDomain, level, title, count, tooltip } }: { line: OfficerLine }) {
  const icon = rankIcon(movementDomain, level);

  return (
    <Tooltip content={tooltip}>
      <span className="flex items-center gap-1 whitespace-nowrap text-[10px] text-slate-700">
        {icon == null ? null : createElement(icon, { "aria-hidden": true, className: `text-xl ${rankIconColourClass(movementDomain)}` })}
        {count === 1 ? title : `${title} ×${count}`}
      </span>
    </Tooltip>
  );
}
