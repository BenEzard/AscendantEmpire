import { tech, yieldGrant } from "@/features/entitysetuptool/components/technologytree/__tests__/technologyFixtures";
import {
  GRANT_BADGE_KINDS,
  GRANT_BADGE_SIZE,
  buildTechnologyGrantBadges,
  describeMapResourceYieldGrant,
  describeOfficerRankGrant,
  describeTargetGrant,
  describeYieldModifierGrant,
  grantBadgeFontSize,
  technologyGrantBadges,
} from "../technologyGrantBadges";

// The wording of every grant, in one place. These strings are what a reader hovers a square to see, what the details panel lists and what a research card's
// square carries as its accessible name, so each case here is a sentence somebody reads rather than an internal shape.
//
// The scaling is the trap worth pinning hardest: the API serves raw stored values, and a percent and a flat amount do not share a scale.

// #region Target grants

describe("a target grant", () => {
  it("names the effect and the target, without the target type a player has no use for", () => {
    expect(
      describeTargetGrant({ targetType: "UnitComponent", targetId: 42, targetDisplayName: "Wooden Haft", grantEffect: "Unlock" }),
    ).toBe("Unlocks Wooden Haft");
  });

  it("says a retiring grant retires, so an unlock and an obsoletion never read alike", () => {
    expect(describeTargetGrant({ targetType: "Asset", targetId: 7, targetDisplayName: "Timber", grantEffect: "Obsolete" })).toBe("Retires Timber");
  });

  it("still names the target type for a deleted target, which is then the only thing identifying it", () => {
    expect(describeTargetGrant({ targetType: "Asset", targetId: 12, targetDisplayName: null, grantEffect: "Unlock" })).toBe(
      "Unlocks Asset #12 — target no longer exists",
    );
  });
});

// #endregion

// #region Yield modifier grants

describe("a yield modifier grant", () => {
  it("unscales the percent and names the biome", () => {
    expect(describeYieldModifierGrant(yieldGrant({ resource: "Hunt", biomeTypeId: "Arid", percentValue: 200 }))).toBe("Hunt +20% in Arid");
  });

  it("says every biome when none is named, since a null biome is not a missing one", () => {
    expect(describeYieldModifierGrant(yieldGrant({ biomeTypeId: null }))).toBe("Hunt +20% in every biome");
  });

  it("words a material grant the same way as a food one", () => {
    expect(describeYieldModifierGrant(yieldGrant({ resource: "Stone", biomeTypeId: null, percentValue: 9000 }))).toBe("Stone +900% in every biome");
  });

  it("unscales a flat amount by a thousand, not by ten", () => {
    expect(describeYieldModifierGrant(yieldGrant({ resource: "Forage", flatValue: 5000, percentValue: 0 }))).toBe("Forage +5 in Arid");
  });

  it("joins both parts when both are set, so neither one hides the other", () => {
    expect(describeYieldModifierGrant(yieldGrant({ resource: "Forage", flatValue: 5000, percentValue: 200 }))).toBe("Forage +5 and +20% in Arid");
  });

  it("keeps a penalty's sign, because either part may be negative", () => {
    expect(describeYieldModifierGrant(yieldGrant({ resource: "Fish", percentValue: -150 }))).toBe("Fish -15% in Arid");
  });

  it("keeps a negative flat amount's sign too, not just a negative percent's", () => {
    expect(describeYieldModifierGrant(yieldGrant({ resource: "Fish", flatValue: -2000, percentValue: 0 }))).toBe("Fish -2 in Arid");
  });

  it("names a grant that carries no value at all, rather than leaving a hole in the sentence", () => {
    // The upsert and a check constraint both reject this, so it only reaches here from a row written before the constraint or by hand — which is the same
    // class of damage a dangling target is, and gets named the same way.
    expect(describeYieldModifierGrant(yieldGrant({ flatValue: 0, percentValue: 0 }))).toBe("Hunt in Arid — grant has no value");
  });

  it("keeps a fraction of a percent the scale allows", () => {
    expect(describeYieldModifierGrant(yieldGrant({ percentValue: 205 }))).toBe("Hunt +20.5% in Arid");
  });
});

// #endregion

describe("a MapResource yield grant", () => {
  const gameBirds = { mapResourceTypeId: 5, mapResourceTypeDisplayName: "Game Birds", biomeTypeId: null, campaignMapGeographyTypeId: null, maximumBonus: 100 };

  it.each([
    [gameBirds, "Game Birds up to +10%"],
    [{ ...gameBirds, biomeTypeId: "Forest" as const }, "Game Birds up to +10% in Forest"],
    [{ ...gameBirds, campaignMapGeographyTypeId: "Hilly" as const }, "Game Birds up to +10% on Hilly tiles"],
    [{ ...gameBirds, biomeTypeId: "Forest" as const, campaignMapGeographyTypeId: "Hilly" as const }, "Game Birds up to +10% in Forest on Hilly tiles"],
  ])("says the most it can add, and where", (grant, expected) => {
    expect(describeMapResourceYieldGrant(grant)).toBe(expected);
  });

  it("is a yield badge, keyed apart by the terrain it names", () => {
    const badges = technologyGrantBadges(tech(1, { mapResourceYieldGrants: [gameBirds, { ...gameBirds, biomeTypeId: "Forest" }] }));

    expect(badges.map((badge) => badge.kind)).toEqual(["yield", "yield"]);
    expect(new Set(badges.map((badge) => badge.key)).size).toBe(2);
  });
});

// #region Officer rank grants

describe("an officer rank grant", () => {
  it("describes a rank grant by its domain and level", () => {
    expect(describeOfficerRankGrant({ movementDomain: "Land", level: 2 })).toBe("Unlocks Land rank level 2");
  });

  it("spaces a two-word domain in the description", () => {
    expect(describeOfficerRankGrant({ movementDomain: "BelowWater", level: 3 })).toBe("Unlocks Below Water rank level 3");
  });
});

// #endregion

// #region One technology's badges

describe("technologyGrantBadges", () => {
  it("composes one badge per grant, in target, yield, rank order", () => {
    const badges = technologyGrantBadges(
      tech(1, {
        grants: [{ targetType: "Asset", targetId: 7, targetCode: "timber", targetDisplayName: "Timber", grantEffect: "Unlock" }],
        yieldModifierGrants: [yieldGrant()],
        officerRankGrants: [{ movementDomain: "Land", level: 2 }],
      }),
    );

    expect(badges.map((badge) => badge.kind)).toEqual(["unlock", "yield", "rank"]);
  });

  it("returns an empty list for a technology that grants nothing, where the map builder omits it instead", () => {
    expect(technologyGrantBadges(tech(1))).toEqual([]);
    expect(buildTechnologyGrantBadges([tech(1)]).has(1)).toBe(false);
  });

  it("gives a technology with a rank grant one badge of the rank kind", () => {
    const badges = technologyGrantBadges(tech(1, { officerRankGrants: [{ movementDomain: "Land", level: 2 }] }));

    expect(badges).toHaveLength(1);
    expect(badges[0].kind).toBe("rank");
  });

  it("keys rank badges apart so a technology granting two levels renders both", () => {
    const badges = technologyGrantBadges(
      tech(1, {
        officerRankGrants: [
          { movementDomain: "Land", level: 2 },
          { movementDomain: "Land", level: 3 },
        ],
      }),
    );

    expect(new Set(badges.map((badge) => badge.key)).size).toBe(2);
  });
});

// #endregion

// #region Badges per technology

describe("buildTechnologyGrantBadges", () => {
  it("gives one badge per grant, in target, yield, rank order", () => {
    const badges = buildTechnologyGrantBadges([
      tech(1, {
        grants: [{ targetType: "Asset", targetId: 7, targetCode: "timber", targetDisplayName: "Timber", grantEffect: "Unlock" }],
        yieldModifierGrants: [yieldGrant(), yieldGrant({ resource: "Forage" })],
        officerRankGrants: [{ movementDomain: "Land", level: 2 }],
      }),
    ]);

    expect(badges.get(1)?.map((badge) => badge.kind)).toEqual(["unlock", "yield", "yield", "rank"]);
  });

  it("gives material yield grants one yield badge each, keyed apart by their resource", () => {
    const badges = buildTechnologyGrantBadges([
      tech(1, {
        yieldModifierGrants: [
          yieldGrant({ resource: "Wood", biomeTypeId: null, percentValue: 9000 }),
          yieldGrant({ resource: "Stone", biomeTypeId: null, percentValue: 9000 }),
          yieldGrant({ resource: "Bone", biomeTypeId: null, percentValue: 9000 }),
        ],
      }),
    ]);

    const technologyBadges = badges.get(1) ?? [];

    expect(technologyBadges.map((badge) => badge.kind)).toEqual(["yield", "yield", "yield"]);
    expect(technologyBadges.map((badge) => badge.label)).toEqual(["Wood +900% in every biome", "Stone +900% in every biome", "Bone +900% in every biome"]);
    expect(new Set(technologyBadges.map((badge) => badge.key)).size).toBe(3);
  });

  it("gives an obsoleting grant its own kind, so the two read differently", () => {
    const badges = buildTechnologyGrantBadges([
      tech(1, { grants: [{ targetType: "Asset", targetId: 7, targetCode: "t", targetDisplayName: "T", grantEffect: "Obsolete" }] }),
    ]);

    expect(badges.get(1)?.[0].kind).toBe("obsolete");
  });

  it("leaves a technology with no grants out of the map entirely", () => {
    expect(buildTechnologyGrantBadges([tech(1)]).has(1)).toBe(false);
  });

  it("keys one technology's badges apart even when two grants differ only in the biome they name", () => {
    const badges = buildTechnologyGrantBadges([tech(1, { yieldModifierGrants: [yieldGrant({ biomeTypeId: "Arid" }), yieldGrant({ biomeTypeId: null })] })]);

    const keys = badges.get(1)?.map((badge) => badge.key) ?? [];

    expect(keys).toHaveLength(2);
    expect(new Set(keys).size).toBe(2);
  });

  it("keys an unlock and an obsoletion of the same target apart, since only the effect separates them", () => {
    const badges = buildTechnologyGrantBadges([
      tech(1, {
        grants: [
          { targetType: "Asset", targetId: 7, targetCode: "t", targetDisplayName: "T", grantEffect: "Unlock" },
          { targetType: "Asset", targetId: 7, targetCode: "t", targetDisplayName: "T", grantEffect: "Obsolete" },
        ],
      }),
    ]);

    const keys = badges.get(1)?.map((badge) => badge.key) ?? [];

    expect(new Set(keys).size).toBe(2);
  });

  it("carries the composed label, so the square and the panel cannot word one grant two ways", () => {
    const badges = buildTechnologyGrantBadges([tech(1, { yieldModifierGrants: [yieldGrant()] })]);

    expect(badges.get(1)?.[0].label).toBe("Hunt +20% in Arid");
  });
});

// #endregion

// #region The kind vocabulary

describe("the kind vocabulary", () => {
  it("gives every kind a letter, so a square never depends on its colour alone", () => {
    for (const kind of ["unlock", "obsolete", "yield", "rank"] as const) {
      expect(GRANT_BADGE_KINDS[kind].letter).toMatch(/^[A-Z]$/);
    }
  });

  it("has no extraction kind, since material yield grants are yield grants", () => {
    expect(Object.keys(GRANT_BADGE_KINDS)).toEqual(["unlock", "obsolete", "yield", "rank"]);
  });

  it("describes every kind in words for the legend", () => {
    for (const kind of Object.values(GRANT_BADGE_KINDS)) {
      expect(kind.description.trim()).not.toBe("");
    }
  });

  it("keeps the tree's letter at eight pixels and scales with the square", () => {
    // A square drawn at twice the tree's size takes twice the letter. The rule lives here rather than in a Tailwind class because Tailwind v4 emits a
    // utility only for a class string it finds literally in the source, so a computed one would silently render at the browser default.
    expect(grantBadgeFontSize(GRANT_BADGE_SIZE)).toBe(8);
    expect(grantBadgeFontSize(24)).toBe(16);
  });
});

// #endregion
