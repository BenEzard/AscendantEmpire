import type { UndeployedUnit } from "@/features/game/api/playerBattleMapApi";
import { waitingForceKey } from "./waitingForces";

/** One of the player's Units in a battle, or a piece of a divided one, deployed or not. */
export type OwnBattlePiece = Pick<UndeployedUnit, "unitInstanceId" | "commandId" | "battleGroupNumber" | "unitTemplateId" | "forceName">;

/** Whether a piece's Force has several Units, wherever they are in the battle. These are the Forces drawn with a border. */
export function isInForceOfSeveralUnits(piece: OwnBattlePiece, ownPieces: readonly OwnBattlePiece[]): boolean {
  return countUnits(wholeForceOf(piece, ownPieces)) > 1;
}

/** Names the pieces that move together: their Force's name, or their Unit Type's when they are one part of a divided Force. */
export function nameOfGroup(
  group: readonly OwnBattlePiece[],
  ownPieces: readonly OwnBattlePiece[],
  unitNameByUnitTemplateId: ReadonlyMap<number, string> | undefined,
): string {
  const [first] = group;
  const isDivided = new Set(wholeForceOf(first, ownPieces).map((piece) => piece.battleGroupNumber)).size > 1;
  const isOneUnitType = group.every((piece) => piece.unitTemplateId === first.unitTemplateId);

  return isDivided && isOneUnitType ?(unitNameByUnitTemplateId?.get(first.unitTemplateId) ?? "Unit") : first.forceName;
}

function wholeForceOf(piece: OwnBattlePiece, ownPieces: readonly OwnBattlePiece[]): OwnBattlePiece[] {
  return ownPieces.filter((other) => waitingForceKey(other) === waitingForceKey(piece));
}

function countUnits(pieces: readonly OwnBattlePiece[]): number {
  return new Set(pieces.map((piece) => piece.unitInstanceId)).size;
}
