// How a Command, or a commissioned Unit, is being divided in the Split Force dialog, and nothing else: no React, no API, no rendering.
//
// Every function returns a new division, or the same object when nothing changes. The rules mirror UnitDivisionRules on the server, and are in
// docs/design/units/military-organisation.md, "Splitting and merging".

import type { BattleGroup } from "@/features/game/api/playerBattleMapApi";
import type { SplitFormationsGroup } from "@/features/game/api/splitForceApi";

import { apportionByLargestRemainder } from "./splitForceModel";

/** A Unit of the Force being split. */
export interface SplitUnit {
  unitInstanceId: number;
  /** Whether its pieces join wherever they meet, rather than only with the original: so for an unled Unit, and for any Unit in a battle. */
  joinsInAnyForce: boolean;
  /** What its pieces add up to: the troops an unled Unit has left, or otherwise its initial strength. In a battle, the initial strength still waiting. */
  size: number;
  healthy: number;
  injured: number;
}

/** A Unit, or a part cut from one. */
export interface SplitPiece {
  id: number;
  unitInstanceId: number;
  size: number;
  /** Whether this is the part the existing Unit becomes. Never so in a battle, where the Unit itself does not change. */
  keepsOriginal: boolean;
}

/** A Unit waiting to be deployed in a battle, or a piece of one already divided. */
export interface BattlePiece {
  unitInstanceId: number;
  size: number;
  battleGroupNumber: number | null;
}

/** One of the Forces the split would produce. Never empty. */
export interface ResultingForce {
  id: number;
  pieces: readonly SplitPiece[];
}

export interface Division {
  units: readonly SplitUnit[];
  /** Left to right, as the dialog lays them out. */
  forces: readonly ResultingForce[];
  /** The next id for a Force or a piece. */
  nextId: number;
}

/** The Force as it stands: one Force, or the battle groups it is already in when they are given. */
export function createDivision(units: readonly SplitUnit[], battlePieces?: readonly BattlePiece[]): Division {
  if (battlePieces == null) {
    const pieces = units.map(({ unitInstanceId, size }, index): SplitPiece => ({ id: index + 1, unitInstanceId, size, keepsOriginal: true }));

    return { units, forces: [{ id: pieces.length + 1, pieces }], nextId: pieces.length + 2 };
  }

  const groupNumbers = [...new Set(battlePieces.map((piece) => piece.battleGroupNumber))];
  const forces = groupNumbers.map(
    (groupNumber, groupIndex): ResultingForce => ({
      id: battlePieces.length + groupIndex + 1,
      pieces: battlePieces.flatMap(({ unitInstanceId, size, battleGroupNumber }, index) =>
        battleGroupNumber === groupNumber ? [{ id: index + 1, unitInstanceId, size, keepsOriginal: false }] : [],
      ),
    }),
  );

  return { units, forces, nextId: battlePieces.length + forces.length + 1 };
}

/** Cuts this much of a piece, or all of it, into a new Force directly to the right. */
export function cutOut(division: Division, pieceId: number, size: number): Division {
  const taken = take(division, pieceId, size);

  // A Force's only piece, taken whole, would just be the same Force again.
  if (taken == null || taken.remaining.pieces.length === 0) {
    return division;
  }

  const newForce: ResultingForce = { id: taken.nextId, pieces: [taken.piece] };

  return {
    ...division,
    forces: division.forces.flatMap((force) => (force.id === taken.remaining.id ? [taken.remaining, newForce] : [force])),
    nextId: taken.nextId + 1,
  };
}

/** Moves this much of a piece, or all of it, into another Force. A Force left with nothing goes. */
export function moveTo(division: Division, pieceId: number, size: number, targetForceId: number): Division {
  const taken = take(division, pieceId, size);

  if (taken == null || taken.remaining.id === targetForceId || !division.forces.some((force) => force.id === targetForceId)) {
    return division;
  }

  return {
    ...division,
    forces: division.forces
      .map((force) => {
        if (force.id === taken.remaining.id) {
          return taken.remaining;
        }

        return force.id === targetForceId ? { ...force, pieces: joinPieces([...force.pieces, taken.piece], division.units) } : force;
      })
      .filter((force) => force.pieces.length > 0),
    nextId: taken.nextId,
  };
}

/** Puts two Forces together, in the place of the earlier one. */
export function joinForces(division: Division, forceId: number, otherForceId: number): Division {
  const joining = division.forces.filter((force) => force.id === forceId || force.id === otherForceId);

  if (joining.length !== 2) {
    return division;
  }

  const [earlier, later] = joining;
  const joined: ResultingForce = { ...earlier, pieces: joinPieces([...earlier.pieces, ...later.pieces], division.units) };

  return { ...division, forces: division.forces.filter((force) => force !== later).map((force) => (force === earlier ? joined : force)) };
}

/** The troops each piece would come away with, by piece id. A preview: the server shares them out itself, in the same way. */
export function pieceTroops(division: Division): ReadonlyMap<number, { troops: number; injured: number }> {
  const allPieces = division.forces.flatMap((force) => force.pieces);
  const troopsByPieceId = new Map<number, { troops: number; injured: number }>();

  for (const unit of division.units) {
    const pieces = allPieces.filter((piece) => piece.unitInstanceId === unit.unitInstanceId);
    const troops = apportionByLargestRemainder(
      pieces.map((piece) => piece.size),
      unit.healthy + unit.injured,
    );
    // By troops rather than size, or rounding could leave a piece with more wounded than troops.
    const injured = apportionByLargestRemainder(troops, unit.injured);

    pieces.forEach((piece, index) => troopsByPieceId.set(piece.id, { troops: troops[index], injured: injured[index] }));
  }

  return troopsByPieceId;
}

/** The division as the server takes it. */
export function toSplitGroups(division: Division): SplitFormationsGroup[] {
  return division.forces.map(({ pieces }) => ({
    pieces: pieces.map(({ unitInstanceId, size, keepsOriginal }) => ({ unitInstanceId, size, keepsOriginal })),
  }));
}

/** The division as the server takes it for a battle. */
export function toBattleGroups(division: Division): BattleGroup[] {
  return division.forces.map(({ pieces }) => ({ pieces: pieces.map(({ unitInstanceId, size }) => ({ unitInstanceId, size })) }));
}

interface TakenPiece {
  piece: SplitPiece;
  /** The Force it came from, without it. Empty when it was all there was. */
  remaining: ResultingForce;
  nextId: number;
}

/** Takes this much of a piece out of its Force, or null when there is no such piece. */
function take(division: Division, pieceId: number, size: number): TakenPiece | null {
  const source = division.forces.find((force) => force.pieces.some((piece) => piece.id === pieceId));
  const piece = source?.pieces.find((candidate) => candidate.id === pieceId);

  if (source == null || piece == null || size <= 0) {
    return null;
  }

  if (size >= piece.size) {
    return { piece, remaining: { ...source, pieces: source.pieces.filter((other) => other !== piece) }, nextId: division.nextId };
  }

  return {
    piece: { id: division.nextId, unitInstanceId: piece.unitInstanceId, size, keepsOriginal: false },
    remaining: { ...source, pieces: source.pieces.map((other) => (other === piece ? { ...piece, size: piece.size - size } : other)) },
    nextId: division.nextId + 1,
  };
}

/**
 * Joins the pieces of a Unit that share a Force: always when it joins in any Force, otherwise only once the piece that keeps the original is there.
 *
 * The joined piece takes the place of the first.
 */
function joinPieces(pieces: readonly SplitPiece[], units: readonly SplitUnit[]): SplitPiece[] {
  return pieces.flatMap((piece, index) => {
    const sameUnit = pieces.filter((other) => other.unitInstanceId === piece.unitInstanceId);
    const joinsInAnyForce = units.some((unit) => unit.unitInstanceId === piece.unitInstanceId && unit.joinsInAnyForce);
    const keepsOriginal = sameUnit.some((other) => other.keepsOriginal);

    if (!joinsInAnyForce && !keepsOriginal) {
      return [piece];
    }

    const isFirst = pieces.findIndex((other) => other.unitInstanceId === piece.unitInstanceId) === index;

    return isFirst ? [{ ...piece, size: sameUnit.reduce((total, other) => total + other.size, 0), keepsOriginal }] : [];
  });
}
