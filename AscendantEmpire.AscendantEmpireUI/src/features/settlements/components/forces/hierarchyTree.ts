import { apportionByLargestRemainder, buildSplitAtoms } from "@/features/game/components/splitForce/splitForceModel";
import { pluralise } from "@/util/pluralise";

import { smallestForceSize, type CommissionedOrganisation, type ForceOrganisation } from "./forceOrganisation";
import type { ChainOfficer } from "./officerChain";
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
  /** What its health bar shows. Set only on a Unit in the field, or an officer's share of one. */
  health?: { healthy: number; injured: number; initialStrength: number };
  /** Undefined for an officer, who is no one unit. */
  imageSrc: string | undefined;
  /** Set only on an officer, whose title is the label. */
  officer?: Pick<ChainOfficer, "id" | "movementDomain" | "level">;
  children: readonly HierarchyNode[];
  /** Set only on a whole Force, or an officer's share of one. */
  forceId?: number;
  /** True for the root of troops with no commander, which is not drawn: they stand side by side. */
  isHeadless?: boolean;
  /** True for a share that is not whole formations, so nothing can be cut from it or moved. */
  isFixed?: boolean;
}

/** A node that is a whole Force. */
export type ForceNode = HierarchyNode & { forceId: number };

/** The whole Command: each officer over what they lead, and each Force down to its smallest formations. Forces that need no officer are directly under the commander. */
export function buildCommandTree(forces: readonly HierarchyForce[], officers: readonly ChainOfficer[]): HierarchyNode {
  const commander = officers.find(({ superiorId }) => superiorId == null);

  if (commander == null) {
    return { ...gather("", forces.map(buildForceNode)), isHeadless: true };
  }

  const soldiers = forces.filter(({ organisation }) => organisation.kind === "commissioned");
  const unled = forces.filter(({ organisation }) => organisation.kind === "unled");
  const shares = soldiers.flatMap((force) => buildShares(force, officers));

  return buildOfficerNode(commander, unled.map(buildForceNode));

  function buildOfficerNode({ id, movementDomain, level, title }: ChainOfficer, others: readonly HierarchyNode[]): HierarchyNode {
    const juniors = officers.filter(({ superiorId }) => superiorId === id).map((junior) => buildOfficerNode(junior, []));
    const led = shares.filter(({ officerId }) => officerId === id).map(({ node }) => node);

    return { ...gather(title, [...juniors, ...led, ...others]), officer: { id, movementDomain, level } };
  }
}

function gather(label: string, children: readonly HierarchyNode[]): HierarchyNode {
  return {
    label,
    troops: children.reduce((total, child) => total + child.troops, 0),
    size: children.reduce((total, child) => total + child.size, 0),
    imageSrc: undefined,
    children,
  };
}

/** What each officer leads of a Force, with the troops it has left shared between them by size. */
function buildShares(force: HierarchyForce, officers: readonly ChainOfficer[]): { officerId: number; node: HierarchyNode }[] {
  const parts = officers.flatMap(({ id, led }) => led.filter(({ forceId }) => forceId === force.id).map(({ troops }) => ({ officerId: id, size: troops })));
  const sizes = parts.map(({ size }) => size);
  const troops = apportionByLargestRemainder(sizes, force.current?.troops ?? force.troops);
  const injured = apportionByLargestRemainder(troops, force.current?.injured ?? 0);
  const smallest = smallestForceSize(force.organisation);
  const isFixed = parts.length > 1 && (smallest == null || sizes.some((size) => size % smallest !== 0));

  return parts.map(({ officerId, size }, index) => {
    const current = force.current && {
      troops: troops[index],
      injured: injured[index],
      initialStrength: (size * force.current.initialStrength) / force.troops,
    };
    const node = buildForceNode({ ...force, troops: size, current });

    return { officerId, node: isFixed ? { ...node, children: [], isFixed } : node };
  });
}

/**
 * The single node standing in for a collapsed branch, labelled by what is in it: "5 Companies", or a line for each kind where they differ.
 *
 * It keeps the image only when the children are all alike, since otherwise no one of them speaks for the rest.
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
    children: [],
  };
}

/** The root's own path. A node's path is its parent's, then its officer's or Force's id, or its position: "command/o2/3/0". */
export const COMMAND_PATH = "command";

export function childPath(parentPath: string, child: HierarchyNode, index: number): string {
  return `${parentPath}/${child.officer == null ? (child.forceId ?? index) : `o${child.officer.id}`}`;
}

/** Whether a node's children can be gathered into one placeholder. A lone child has nothing to be gathered with. */
export function canCollapse(node: HierarchyNode): boolean {
  return !node.isHeadless && node.children.length > 1;
}

/** What the player has collapsed. A choice made for a level also covers Forces added later, until a branch is set on its own. */
export interface CollapseState {
  levels: ReadonlyMap<number, boolean>;
  /** Branches set on their own since their level last was, by path. */
  branches: ReadonlyMap<string, boolean>;
}

export const INITIAL_COLLAPSE_STATE: CollapseState = { levels: new Map(), branches: new Map() };

/** Levels deeper than this start collapsed, since a large Command has far too many of its smallest formations to show at once. */
const DEEPEST_OPEN_LEVEL = 3;

export function isBranchCollapsed({ levels, branches }: CollapseState, path: string, node: HierarchyNode): boolean {
  const level = levelBelow(path);
  const isFormation = node.officer == null && node.forceId == null;

  return branches.get(path) ?? levels.get(level) ?? (isFormation || level > DEEPEST_OPEN_LEVEL);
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

/** The level a node's branch leads to: the root's leads to level 1. */
function levelBelow(path: string): number {
  return path.split("/").length;
}

/** One row of the tree, counted from the one under the root as level 1, that can be collapsed as a whole. */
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
        isCollapsed: (visibleBranches.length > 0 ? visibleBranches : branches).every(({ node, path }) => isBranchCollapsed(collapse, path, node)),
        isHidden: visibleBranches.length === 0,
      });
    }

    row = row.flatMap(({ node, path, isVisible }) =>
      node.children.map((child, index) => ({
        node: child,
        path: childPath(path, child, index),
        isVisible: isVisible && !(canCollapse(node) && isBranchCollapsed(collapse, path, node)),
      })),
    );
  }

  return levels;
}

/**
 * A whole Force, down to its smallest formations. One that is not a whole number of them is a single card, since nothing can be cut from it.
 *
 * The server has to agree on what can be cut: see UnitDivisionRules.HasSeveralFormations.
 */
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
    children: [],
    forceId: id,
  };

  if (organisation.kind === "unled") {
    const groupSizes = buildSplitAtoms(size, organisation.baseSize);

    if (groupSizes.length < 2) {
      return whole;
    }

    const groupTroops = apportionByLargestRemainder(groupSizes, troops);
    const children = groupSizes.map(
      (groupSize, index): HierarchyNode => ({ label: `${displayName} group`, troops: groupTroops[index], size: groupSize, imageSrc, children: [] }),
    );

    return { ...whole, children };
  }

  const { tiers } = organisation;

  if (tiers.length === 0 || size % tiers[0].size !== 0) {
    return whole;
  }

  const tier = tiers.find((candidate) => candidate.size >= size);

  if (tier == null) {
    return { ...whole, children: buildFormations(template, organisation, tiers[tiers.length - 1].size, size, troops) };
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
function buildFormationNode(template: UnlockedUnitTemplate, organisation: CommissionedOrganisation, size: number, troops: number): HierarchyNode {
  const tierIndex = organisation.tiers.findIndex((candidate) => candidate.size >= size);
  const tier = organisation.tiers[tierIndex];

  return {
    label: tier.name,
    pluralLabel: tier.namePlural,
    troops,
    size,
    imageSrc: template.imageSrc,
    children: tierIndex === 0 ? [] : buildFormations(template, organisation, organisation.tiers[tierIndex - 1].size, size, troops),
  };
}

/** Everything directly under a node of this size: full formations of the size given, and the remainder last. */
function buildFormations(template: UnlockedUnitTemplate, organisation: CommissionedOrganisation, formationSize: number, size: number, troops: number): HierarchyNode[] {
  const sizes = fillWith(formationSize, size);
  const troopShares = apportionByLargestRemainder(sizes, troops);

  return sizes.map((childSize, index) => buildFormationNode(template, organisation, childSize, troopShares[index]));
}

/** Full formations of the size given, then whatever is left over. */
function fillWith(formationSize: number, total: number): number[] {
  const remainder = total % formationSize;
  const full = Array<number>(Math.floor(total / formationSize)).fill(formationSize);

  return remainder === 0 ? full : [...full, remainder];
}
