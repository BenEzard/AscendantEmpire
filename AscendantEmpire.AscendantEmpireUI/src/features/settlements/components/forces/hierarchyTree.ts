import { apportionByLargestRemainder, buildSplitAtoms } from "@/features/game/components/splitForce/splitForceModel";
import type { DomainType } from "@/features/unitdesign/types/UnitComponent";
import { pluralise } from "@/util/pluralise";

import type { ForceOrganisation } from "./forceOrganisation";
import type { UnlockedUnitTemplate } from "./unitTemplates";

/** A Force being recruited, or one in the field being split, with the organisation it is sized by. */
export interface HierarchyForce {
  /** Tells apart Forces of the same unit and size. Never reused within a Command. */
  id: number;
  template: UnlockedUnitTemplate;
  organisation: ForceOrganisation;
  /** The full size, which sets the formations. */
  troops: number;
  /** What is left of it in the field. Absent for recruits, who are at full strength. */
  current?: { troops: number; injured: number; initialStrength: number };
}

/** The rank of the officer commanding a node. */
export interface CommandingRank {
  movementDomain: DomainType | null;
  level: number;
  title: string | undefined;
}

export interface HierarchyNode {
  label: string;
  /** What to call it when counting several, where the label alone would read as single troops: "2 Settler forces", not "2 Settlers". */
  countedAs?: string;
  /** What several of it are called, where the player has a say in that. Otherwise the regular English plural is used. */
  pluralLabel?: string;
  /** The troops it has now. */
  troops: number;
  /** The troops it has at full strength. */
  size: number;
  /** What its health bar shows. Set only on a whole Unit in the field. */
  health?: { healthy: number; injured: number; initialStrength: number };
  /** Undefined for the Command itself, which is no one unit. */
  imageSrc: string | undefined;
  /** Null where nobody commands, as in an unled Force. */
  rank: CommandingRank | null;
  children: readonly HierarchyNode[];
  /** Set only on the node that is a whole Force. */
  forceId?: number;
}

/** A node that is a whole Force. */
export type ForceNode = HierarchyNode & { forceId: number };

export type CommandNode = HierarchyNode & { children: readonly ForceNode[] };

/** Mirrors PlayerOfficerRank.MAX_LEVEL. */
const MAX_RANK_LEVEL = 6;

/** The whole Command: its commander over each Force, and each Force down to its smallest formations. */
export function buildCommandTree(forces: readonly HierarchyForce[]): CommandNode {
  const children = forces.map(buildForceNode);

  return {
    label: "Command",
    troops: children.reduce((total, child) => total + child.troops, 0),
    size: children.reduce((total, child) => total + child.size, 0),
    imageSrc: undefined,
    rank: commanderRank(forces, children),
    children,
  };
}

/**
 * The single node standing in for a collapsed branch, labelled by what is in it: "5 Companies", or a line for each kind where they differ.
 *
 * It keeps the insignia and image only when the children are all alike, since otherwise no one of them speaks for the rest.
 */
export function summariseChildren(children: readonly HierarchyNode[]): HierarchyNode {
  const countByName = new Map<string, number>();
  const pluralByName = new Map<string, string>();

  for (const { label, countedAs = label, pluralLabel = pluralise(countedAs) } of children) {
    countByName.set(countedAs, (countByName.get(countedAs) ?? 0) + 1);
    pluralByName.set(countedAs, pluralLabel);
  }

  const areAlike = countByName.size === 1;

  return {
    label: [...countByName].map(([name, count]) => `${count} ${count === 1 ? name : pluralByName.get(name)}`).join("\n"),
    troops: children.reduce((total, child) => total + child.troops, 0),
    size: children.reduce((total, child) => total + child.size, 0),
    imageSrc: areAlike ? children[0].imageSrc : undefined,
    rank: areAlike ? children[0].rank : null,
    children: [],
  };
}

/** The Command's own path. A node's path is its parent's, then its Force's id or its position: "command/3/0". */
export const COMMAND_PATH = "command";

export function childPath(parentPath: string, child: HierarchyNode, index: number): string {
  return `${parentPath}/${child.forceId ?? index}`;
}

/** Whether a node's children can be gathered into one placeholder. A lone child has nothing to be gathered with. */
export function canCollapse(node: HierarchyNode): boolean {
  return node.children.length > 1;
}

/** What the player has collapsed. A choice made for a level also covers Forces added later, until a branch is set on its own. */
export interface CollapseState {
  levels: ReadonlyMap<number, boolean>;
  /** Branches set on their own since their level last was, by path. */
  branches: ReadonlyMap<string, boolean>;
}

export const INITIAL_COLLAPSE_STATE: CollapseState = { levels: new Map(), branches: new Map() };

/** Levels deeper than this start collapsed, since a large Force has far too many of its smallest formations to show at once. */
const DEEPEST_OPEN_LEVEL = 2;

export function isBranchCollapsed({ levels, branches }: CollapseState, path: string): boolean {
  const level = levelBelow(path);

  return branches.get(path) ?? levels.get(level) ?? level > DEEPEST_OPEN_LEVEL;
}

export function withBranchCollapsed({ levels, branches }: CollapseState, path: string, isCollapsed: boolean): CollapseState {
  return { levels, branches: new Map(branches).set(path, isCollapsed) };
}

export function withLevelCollapsed({ levels, branches }: CollapseState, level: number, isCollapsed: boolean): CollapseState {
  return {
    levels: new Map(levels).set(level, isCollapsed),
    branches: new Map([...branches].filter(([path]) => levelBelow(path) !== level)),
  };
}

/** The level a node's branch leads to: the Command's leads to level 1. */
function levelBelow(path: string): number {
  return path.split("/").length;
}

/** One row of the tree, counted from the Forces as level 1, that can be collapsed as a whole. */
export interface HierarchyLevel {
  level: number;
  isCollapsed: boolean;
  /** True when a collapsed level above is hiding all of it. */
  isHidden: boolean;
}

/** The levels with anything to collapse, topmost first. */
export function collapsibleLevels(tree: HierarchyNode, collapse: CollapseState): readonly HierarchyLevel[] {
  const levels: HierarchyLevel[] = [];
  let row = [{ node: tree, path: COMMAND_PATH, isVisible: true }];

  for (let level = 1; row.length > 0; level++) {
    const branches = row.filter(({ node }) => canCollapse(node));
    const visibleBranches = branches.filter(({ isVisible }) => isVisible);

    if (branches.length > 0) {
      levels.push({
        level,
        // Judged by what the player can see, so the button always does something visible.
        isCollapsed: (visibleBranches.length > 0 ? visibleBranches : branches).every(({ path }) => isBranchCollapsed(collapse, path)),
        isHidden: visibleBranches.length === 0,
      });
    }

    row = row.flatMap(({ node, path, isVisible }) =>
      node.children.map((child, index) => ({
        node: child,
        path: childPath(path, child, index),
        isVisible: isVisible && !(canCollapse(node) && isBranchCollapsed(collapse, path)),
      })),
    );
  }

  return levels;
}

/** A commander outranks everyone beneath them, so sits one level above the most senior officer leading a Force. */
function commanderRank(forces: readonly HierarchyForce[], nodes: readonly HierarchyNode[]): CommandingRank | null {
  let commander: CommandingRank | null = null;

  nodes.forEach(({ rank }, index) => {
    const { organisation } = forces[index];

    if (rank == null || organisation.kind === "unled") {
      return;
    }

    const level = Math.min(rank.level + 1, MAX_RANK_LEVEL);

    if (commander == null || level > commander.level) {
      commander = { movementDomain: rank.movementDomain, level, title: organisation.rankTitles[level - 1] };
    }
  });

  return commander;
}

/** A whole Force, down to its smallest formations. One whose size fits none of the player's tiers is a single card, since nothing can be cut from it. */
export function buildForceNode({ id, template, organisation, troops: size, current }: HierarchyForce): ForceNode {
  const { displayName, imageSrc } = template;
  const troops = current?.troops ?? size;
  const whole: ForceNode = {
    label: displayName,
    countedAs: `${displayName} force`,
    troops,
    size,
    health: current && { healthy: current.troops - current.injured, injured: current.injured, initialStrength: current.initialStrength },
    imageSrc,
    rank: null,
    children: [],
    forceId: id,
  };

  if (organisation.kind === "unled") {
    const groupSizes = buildSplitAtoms(size, organisation.baseSize).map((atom) => atom.size);

    if (groupSizes.length < 2) {
      return whole;
    }

    const groupTroops = apportionByLargestRemainder(groupSizes, troops);
    const children = groupSizes.map(
      (groupSize, index): HierarchyNode => ({ label: `${displayName} group`, troops: groupTroops[index], size: groupSize, imageSrc, rank: null, children: [] }),
    );

    return { ...whole, children };
  }

  const { tiers } = organisation;
  const tier = tiers.find((candidate) => candidate.size >= size);

  if (tier == null || size % tiers[0].size !== 0) {
    return whole;
  }

  return {
    ...whole,
    ...buildFormationNode(template, organisation, size, troops),
    label: `${displayName} ${tier.name}`,
    countedAs: undefined,
    pluralLabel: `${displayName} ${tier.namePlural}`,
  };
}

/** A formation of the smallest tier that can hold it, filled with full formations of the tier below and the remainder last. */
function buildFormationNode(
  template: UnlockedUnitTemplate,
  organisation: Extract<ForceOrganisation, { kind: "commissioned" }>,
  size: number,
  troops: number,
): HierarchyNode {
  const tierIndex = organisation.tiers.findIndex((candidate) => candidate.size >= size);
  const tier = organisation.tiers[tierIndex];
  const childSizes = tierIndex === 0 ? [] : fillWith(organisation.tiers[tierIndex - 1].size, size);
  const childTroops = apportionByLargestRemainder(childSizes, troops);

  return {
    label: tier.name,
    pluralLabel: tier.namePlural,
    troops,
    size,
    imageSrc: template.imageSrc,
    rank: { movementDomain: organisation.movementDomain, level: tierIndex + 1, title: organisation.rankTitles[tierIndex] },
    children: childSizes.map((childSize, index) => buildFormationNode(template, organisation, childSize, childTroops[index])),
  };
}

/** Full formations of the size given, then whatever is left over. */
function fillWith(formationSize: number, total: number): number[] {
  const remainder = total % formationSize;
  const full = Array<number>(Math.floor(total / formationSize)).fill(formationSize);

  return remainder === 0 ? full : [...full, remainder];
}
