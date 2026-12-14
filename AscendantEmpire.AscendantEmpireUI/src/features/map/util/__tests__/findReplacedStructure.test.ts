import type { StructureDisplayInfoDto, TileSlot } from "@/features/map/api/structureDisplayApi";
import { findReplacedStructure } from "../findReplacedStructure";

function kind(structureId: number, code: string, slots: TileSlot[]): StructureDisplayInfoDto {
  return { structureId, code, name: code, mapImagePath: "", slots };
}

const village = kind(1, "village", ["Primary"]);
const watchTower = kind(2, "wooden-watch-tower", ["Primary"]);
const palisade = kind(3, "palisade", ["Secondary"]);
const totemPole = kind(4, "wooden-totem-pole", ["Secondary"]);

const kindByCode = new Map([village, watchTower, palisade, totemPole].map((structureKind) => [structureKind.code, structureKind]));

function standing(...codes: string[]) {
  return codes.map((structureCode) => ({ structureCode }));
}

describe("findReplacedStructure", () => {
  it("replaces nothing on an empty tile, even before the catalogue has loaded", () => {
    expect(findReplacedStructure([], "village", undefined)).toEqual({ kind: "none" });
  });

  it("leaves a structure in another slot standing", () => {
    expect(findReplacedStructure(standing("palisade"), "village", kindByCode)).toEqual({ kind: "none" });
  });

  it("names the structure in the same slot, past one in another slot", () => {
    expect(findReplacedStructure(standing("palisade", "wooden-watch-tower"), "village", kindByCode)).toEqual({
      kind: "replaces",
      current: watchTower,
      proposed: village,
    });
  });

  it("applies to every slot, not only Primary", () => {
    expect(findReplacedStructure(standing("palisade"), "wooden-totem-pole", kindByCode)).toEqual({
      kind: "replaces",
      current: palisade,
      proposed: totemPole,
    });
  });

  /** A loss is permanent, so not being able to tell must never read as nothing being lost. */
  it("says it cannot tell when the catalogue is missing, or does not know the standing structure", () => {
    expect(findReplacedStructure(standing("wooden-watch-tower"), "village", undefined)).toEqual({ kind: "unknown" });
    expect(findReplacedStructure(standing("aqueduct"), "village", kindByCode)).toEqual({ kind: "unknown" });
  });
});
