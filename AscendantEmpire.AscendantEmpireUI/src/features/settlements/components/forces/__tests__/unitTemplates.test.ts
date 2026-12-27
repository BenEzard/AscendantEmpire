import { toUnlockedUnitTemplates } from "../unitTemplates";
import { templateSummary } from "./unitTemplateFixtures";

/** Stands in for the sprite folder, so that adding a picture to it cannot change what these tests see. */
vi.mock("@/features/map/util/unitDisplayImageResolver", () => ({
  resolveUnitMapImageSrc: (path: string) => (["bowman_40px.png", "bowman_120px.png", "tracker_40px.png"].includes(path) ? `/sprites/${path}` : undefined),
}));

describe("toUnlockedUnitTemplates", () => {
  /** Sight reveals whole tiles only, so a part of one must not be promised. */
  it("converts the server's fixed-point figures, rounding sight down to whole tiles", () => {
    const [template] = toUnlockedUnitTemplates([
      templateSummary(1, "Scout", {
        hitpoints: 12500,
        power: 2000,
        campaignMovementPoints: 4000,
        battlefieldMovementPoints: 5000,
        totalSight: 3900,
        totalDetection: 6000,
        totalVisibility: 7000,
        totalWeight: 8000,
        carryingCapacity: 15000,
      }),
    ]);

    expect(template).toMatchObject({
      hitpoints: 12.5,
      power: 2,
      campaignMovement: 4,
      battleMovement: 5,
      sight: 3,
      detection: 6,
      visibility: 7,
      weight: 8,
      carryingCapacity: 15,
    });
  });

  it("leaves out a template that was never compiled, which has nothing to size or describe it by", () => {
    const uncompiled = { ...templateSummary(1, "Draft"), stats: null };

    expect(toUnlockedUnitTemplates([uncompiled, templateSummary(2, "Scout")]).map((template) => template.displayName)).toEqual(["Scout"]);
  });

  it("sorts by display name, ignoring case", () => {
    const templates = toUnlockedUnitTemplates([templateSummary(1, "Warrior"), templateSummary(2, "archer"), templateSummary(3, "Settler")]);

    expect(templates.map((template) => template.displayName)).toEqual(["archer", "Settler", "Warrior"]);
  });

  it.each([null, "", "  "])("treats the description %j as none at all", (description) => {
    const [template] = toUnlockedUnitTemplates([{ ...templateSummary(1, "Scout"), description }]);

    expect(template.description).toBeNull();
  });

  /** The Unit Designer saves its base's artwork, which is served from public/ rather than bundled with the map sprites. */
  it.each([
    { source: "a map sprite", mapImagePath: "bowman_40px.png", expected: expect.stringContaining("bowman_40px") },
    { source: "a player's design", mapImagePath: "/unit-design/base/human.png", expected: "/unit-design/base/human.png" },
    { source: "an unknown file", mapImagePath: "missing.png", expected: undefined },
  ])("finds the picture for $source", ({ mapImagePath, expected }) => {
    const [template] = toUnlockedUnitTemplates([{ ...templateSummary(1, "Scout"), mapImagePath }]);

    expect(template.imageSrc).toEqual(expected);
  });

  it.each([
    { source: "the larger version of a sprite", mapImagePath: "bowman_40px.png", expected: expect.stringContaining("bowman_120px") },
    { source: "the sprite itself when it has no larger version", mapImagePath: "tracker_40px.png", expected: expect.stringContaining("tracker_40px") },
    { source: "a player's design as it is", mapImagePath: "/unit-design/base/human.png", expected: "/unit-design/base/human.png" },
  ])("uses $source for the large picture", ({ mapImagePath, expected }) => {
    const [template] = toUnlockedUnitTemplates([{ ...templateSummary(1, "Scout"), mapImagePath }]);

    expect(template.largeImageSrc).toEqual(expected);
  });
});
