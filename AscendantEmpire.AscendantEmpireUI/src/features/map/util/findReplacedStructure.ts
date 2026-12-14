import type { StructureDisplayInfoDto } from "@/features/map/api/structureDisplayApi";

/** What building a structure on a tile would do to the ones already there. */
export type StructureReplacement =
  /** Nothing standing there shares a slot with the proposed structure. */
  | { kind: "none" }
  | { kind: "replaces"; current: StructureDisplayInfoDto; proposed: StructureDisplayInfoDto }
  /** Something is standing there, but the catalogue cannot say which slot it or the proposed structure takes. */
  | { kind: "unknown" };

/**
 * Works out which structure on a tile a new one would replace.
 *
 * A tile holds one structure per slot, so only a structure sharing a slot with the proposed kind is replaced: a village takes a
 * watch tower's place, but leaves a palisade standing.
 */
export function findReplacedStructure(
  standingStructures: readonly { structureCode: string }[],
  proposedCode: string,
  kindByCode: ReadonlyMap<string, StructureDisplayInfoDto> | undefined,
): StructureReplacement {
  if (standingStructures.length === 0) {
    return { kind: "none" };
  }

  const proposed = kindByCode?.get(proposedCode);

  if (proposed == null || proposed.slots.length === 0) {
    return { kind: "unknown" };
  }

  const standingKinds = standingStructures.map((structure) => kindByCode?.get(structure.structureCode));
  const current = standingKinds.find((kind) => kind?.slots.some((slot) => proposed.slots.includes(slot)));

  if (current != null) {
    return { kind: "replaces", current, proposed };
  }

  return standingKinds.some((kind) => kind == null || kind.slots.length === 0) ? { kind: "unknown" } : { kind: "none" };
}
