import { http } from "@/api/http";

export interface StructureDisplayInfoDto {
  structureId: number;
  /**
   * The kind's stable catalogue code, e.g. "village".
   *
   * What the artwork is keyed on. The live map read sends a code on each observed structure, but a last-known-structure
   * marker carries only an id, so this catalogue is how that marker resolves the kind's art.
   */
  code: string;
  /** The kind's name — "Watchtower", "Village". Not a name for any individual structure of that kind. */
  name: string;
  mapImagePath: string;
  /** The tile slots this kind takes. Empty when the API did not say. */
  slots: TileSlot[];
}

/** Mirrors the single-slot members of the C# TileSlotType enum by name. */
export type TileSlot = "Primary" | "Secondary" | "Transportation" | "Environmental";

const TILE_SLOTS: readonly TileSlot[] = ["Primary", "Secondary", "Transportation", "Environmental"];

// TileSlotType is a flags enum, so a kind taking several slots arrives as one string: "Primary, Secondary".
type StructureDisplayInfoWireDto = Partial<Omit<StructureDisplayInfoDto, "slots"> & { requiresSlotType: string }>;

type StructureDisplayResponseWireDto = Partial<{
  structureDisplayInfo: StructureDisplayInfoWireDto[];
}>;

function normalizeStructureDisplayInfo(info: StructureDisplayInfoWireDto): StructureDisplayInfoDto {
  const slotNames = (info.requiresSlotType ?? "").split(",").map((slotName) => slotName.trim());

  return {
    structureId: info.structureId ?? 0,
    code: info.code ?? "",
    name: info.name ?? "",
    mapImagePath: info.mapImagePath ?? "",
    slots: TILE_SLOTS.filter((slot) => slotNames.includes(slot)),
  };
}

/** Every kind of structure the campaign map can show. The catalogue is global, so nothing about the game is sent or needed. */
export async function getStructureDisplayInfo(): Promise<StructureDisplayInfoDto[]> {
  const { data } = await http.get<StructureDisplayResponseWireDto>("/structures/display");

  return (data.structureDisplayInfo ?? []).map(normalizeStructureDisplayInfo);
}
