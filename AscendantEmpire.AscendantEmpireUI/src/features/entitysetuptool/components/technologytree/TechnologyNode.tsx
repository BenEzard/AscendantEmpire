import React from "react";
import {
  GRANT_BADGE_CORNER_RADIUS,
  GRANT_BADGE_KINDS,
  GRANT_BADGE_LETTER_CLASS,
  GRANT_BADGE_SIZE,
  grantBadgeFontSize,
  type GrantBadge,
} from "@/util/technologyGrantBadges";
import type { TechnologyNodeState } from "../../tools/technologyTreeGraph";
import type { LaidOutTechnologyNode } from "../../tools/technologyTreeLayout";

/** How each state paints the box. Every related state also differs in stroke weight, so the three are never told apart by colour alone. */
const STATE_CLASSES: Record<TechnologyNodeState, { rect: string; strokeWidth: number; groupOpacity: number }> = {
  base: { rect: "fill-white stroke-slate-300", strokeWidth: 1, groupOpacity: 1 },
  selected: { rect: "fill-selection-wash stroke-selection", strokeWidth: 2.5, groupOpacity: 1 },
  prerequisite: { rect: "fill-sky-50 stroke-sky-500", strokeWidth: 2, groupOpacity: 1 },
  dependent: { rect: "fill-emerald-50 stroke-emerald-500", strokeWidth: 2, groupOpacity: 1 },
  // Faded rather than recoloured: "not related to what you picked" is a matter of prominence, and fading says it without needing a hue of its own.
  dimmed: { rect: "fill-white stroke-slate-200", strokeWidth: 1, groupOpacity: 0.3 },
};

/** Where the bucket dots sit, measured in from the box's right edge. */
const BUCKET_DOT_RADIUS = 2.5;
const BUCKET_DOT_SPACING = 9;
const BUCKET_DOT_INSET = 11;

/** Where the grant squares sit: the line the code used to occupy, left-aligned, so the box reads as what the technology gives on the left and what it costs on the right. */
const GRANT_BADGE_GAP = 3;
const GRANT_BADGE_TOP = 26;
const GRANT_BADGE_LEFT = 8;

/**
 * How many squares the row draws before it stops counting them individually.
 *
 * A limit on how much a 176px box can say at a glance, not on what fits — the row has room for a couple more before it would reach the bucket dots. The rest
 * are replaced by a marker that names them, so nothing is silently dropped.
 */
const MAX_GRANT_BADGES = 6;

export interface TechnologyNodeProps {
  node: LaidOutTechnologyNode;
  state: TechnologyNodeState;
  /** What this technology grants. Absent for a technology that grants nothing, which is most of them. */
  badges?: readonly GrantBadge[];
  onSelect: (id: number) => void;
}

/**
 * One technology, as a box on the canvas.
 *
 * Memoised and given only primitives and a stable callback, because there are a couple of hundred of these and a pan must not re-render any of them.
 *
 * Hover is left entirely to CSS — a hovered id in React state would re-render the whole node layer on every pointer move across the canvas, and nothing
 * outside the box needs to know what the pointer is over. The tooltip is a native SVG title for the same reason.
 */
const TechnologyNode = React.memo(function TechnologyNode({ node, state, badges = [], onSelect }: TechnologyNodeProps) {
  const styling = STATE_CLASSES[state];

  const shownBadges = badges.slice(0, MAX_GRANT_BADGES);
  const hiddenBadges = badges.slice(MAX_GRANT_BADGES);

  const buckets: string[] = [];

  if (node.usesDirected) {
    buckets.push("directed");
  }

  if (node.usesExperience) {
    buckets.push("experience");
  }

  if (node.usesDiffusion) {
    buckets.push("diffusion");
  }

  const prerequisiteSummary = `${node.prerequisiteCount} ${node.prerequisiteCount === 1 ? "prerequisite" : "prerequisites"}`;
  const dependentSummary = `${node.dependentCount} ${node.dependentCount === 1 ? "dependent" : "dependents"}`;
  const tooltip = `${node.displayName} — ${prerequisiteSummary}, ${dependentSummary}`;

  return (
    <g
      className="group cursor-pointer"
      transform={`translate(${node.x} ${node.y})`}
      opacity={styling.groupOpacity}
      data-state={state}
      data-testid={`technology-node-${node.id}`}
      onClick={() => onSelect(node.id)}>
      <title>{tooltip}</title>

      <rect
        width={node.width}
        height={node.height}
        rx={6}
        strokeWidth={styling.strokeWidth}
        className={`${styling.rect} group-hover:stroke-slate-600`}
      />

      {/* A notch across the top-right corner of the selected box, so the selection reads without relying on the selection colour. */}
      {state === "selected" && (
        <path d={`M${node.width - 14} 0 L${node.width} 0 L${node.width} 14 Z`} className="fill-selection" data-testid={`technology-node-notch-${node.id}`} />
      )}

      <text x={8} y={20} className="pointer-events-none fill-slate-900 text-[13px] font-medium">
        {node.label}
      </text>
      {/* One square per grant, each with the grant's own sentence as its tooltip. A nested title wins over the group's, so hovering a square says what it
          grants rather than repeating the edge counts — and no hover state is needed to do it. */}
      {shownBadges.map((badge, index) => {
        const kind = GRANT_BADGE_KINDS[badge.kind];
        const x = GRANT_BADGE_LEFT + index * (GRANT_BADGE_SIZE + GRANT_BADGE_GAP);

        return (
          <g key={badge.key} data-grant-kind={badge.kind}>
            <title>{badge.label}</title>

            <rect
              x={x}
              y={GRANT_BADGE_TOP}
              width={GRANT_BADGE_SIZE}
              height={GRANT_BADGE_SIZE}
              rx={GRANT_BADGE_CORNER_RADIUS}
              strokeWidth={1}
              className={kind.rectClass}
            />

            <text
              x={x + GRANT_BADGE_SIZE / 2}
              y={GRANT_BADGE_TOP + GRANT_BADGE_SIZE / 2}
              textAnchor="middle"
              dominantBaseline="central"
              style={{ fontSize: grantBadgeFontSize(GRANT_BADGE_SIZE) }}
              className={`pointer-events-none ${GRANT_BADGE_LETTER_CLASS} ${kind.textClass}`}>
              {kind.letter}
            </text>
          </g>
        );
      })}

      {/* The squares stop where the bucket dots begin, so the remainder is counted rather than drawn — and named, because a bare "+3" says nothing. */}
      {hiddenBadges.length > 0 && (
        <text
          x={GRANT_BADGE_LEFT + shownBadges.length * (GRANT_BADGE_SIZE + GRANT_BADGE_GAP)}
          y={GRANT_BADGE_TOP + GRANT_BADGE_SIZE / 2}
          dominantBaseline="central"
          className="fill-slate-500 text-[9px] font-medium"
          data-testid={`technology-node-grant-overflow-${node.id}`}>
          <title>{hiddenBadges.map((badge) => badge.label).join(", ")}</title>
          {`+${hiddenBadges.length}`}
        </text>
      )}

      {/* One dot per research bucket the technology actually uses. A bucket it does not use has no dot at all, matching the data model, where an unused
          bucket has no requirement rather than a requirement of zero. */}
      {buckets.map((bucket, index) => (
        <circle
          key={bucket}
          cx={node.width - BUCKET_DOT_INSET - index * BUCKET_DOT_SPACING}
          cy={node.height - 11}
          r={BUCKET_DOT_RADIUS}
          className="pointer-events-none fill-slate-400"
          data-bucket={bucket}
        />
      ))}

      {/* Only reachable from a catalogue the upsert would have rejected, but the whole point of showing it is that somebody can see it went wrong. */}
      {node.isInCycle && (
        <text x={node.width - 8} y={20} textAnchor="end" className="pointer-events-none fill-[var(--bs-danger)] text-[12px] font-bold">
          ⟲
        </text>
      )}
    </g>
  );
});

export default TechnologyNode;
