import { createElement } from "react";

import { rankIcon, rankIconColourClass } from "@/components/game/rankIcons";
import { Tooltip } from "@/components/ui";

import type { CommandingRank, HierarchyNode } from "./hierarchyTree";

/** One node of a Command: its commanding officer's insignia over its unit, name and strength. */
export default function HierarchyNodeCard({ node }: { node: HierarchyNode }) {
  return (
    <div className="flex min-w-14 flex-col items-center rounded-md border border-slate-300 bg-white p-1 text-center">
      {node.rank != null ? <RankInsignia rank={node.rank} /> : null}
      {node.imageSrc != null ? <img className="h-10 w-10 object-contain" alt="" src={node.imageSrc} draggable={false} /> : null}
      <span className="whitespace-pre text-xs font-semibold text-slate-800">{node.label}</span>
      <span className="text-[10px] text-slate-500">
        {node.troops.toLocaleString()}
        {node.injured ? ` (${node.injured.toLocaleString()} wounded)` : null}
      </span>
    </div>
  );
}

function RankInsignia({ rank }: { rank: CommandingRank }) {
  const icon = rankIcon(rank.movementDomain, rank.level);
  const title = rank.title ?? `Rank ${rank.level}`;

  return icon == null ? null : (
    <Tooltip content={title}>
      <span role="img" aria-label={title} className={`text-xl ${rankIconColourClass(rank.movementDomain)}`}>
        {createElement(icon, { "aria-hidden": true })}
      </span>
    </Tooltip>
  );
}
