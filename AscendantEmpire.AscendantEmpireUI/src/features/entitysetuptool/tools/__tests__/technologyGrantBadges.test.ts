import { extractionGrant, sustenanceGrant, tech } from "../../components/technologytree/__tests__/technologyFixtures";
import {
  GRANT_BADGE_KINDS,
  buildTechnologyGrantBadges,
  describeExtractionEfficiencyGrant,
  describeSustenanceModifierGrant,
  describeTargetGrant,
} from "../technologyGrantBadges";

// The wording of every grant, in one place. These strings are what a reader hovers a square to see and what the details panel lists, so each case here is a
// sentence somebody reads rather than an internal shape.
//
// The scaling is the trap worth pinning hardest: the API serves raw stored values, and a percent and a flat amount do not share a scale.

// ─── Target grants ──────────────────────────────────────────────────────────────

describe("a target grant", () => {
  it("names the effect, the humanised target type and the target", () => {
    expect(
      describeTargetGrant({ targetType: "UnitComponent", targetId: 42, targetCode: "Haft", targetDisplayName: "Wooden Haft", grantEffect: "Unlock" }),
    ).toBe("Unlocks Unit component — Wooden Haft");
  });

  it("says a retiring grant retires, so an unlock and an obsoletion never read alike", () => {
    expect(describeTargetGrant({ targetType: "Asset", targetId: 7, targetCode: "timber", targetDisplayName: "Timber", grantEffect: "Obsolete" })).toBe(
      "Retires Asset — Timber",
    );
  });

  it("reports a deleted target by id rather than rendering a null name", () => {
    expect(describeTargetGrant({ targetType: "Asset", targetId: 12, targetCode: null, targetDisplayName: null, grantEffect: "Unlock" })).toBe(
      "Unlocks Asset #12 — target no longer exists",
    );
  });
});

// ─── Sustenance modifier grants ─────────────────────────────────────────────────

describe("a sustenance modifier grant", () => {
  it("unscales the percent and names the biome", () => {
    expect(describeSustenanceModifierGrant(sustenanceGrant({ resource: "Hunt", biomeTypeId: "Arid", percentValue: 200 }))).toBe("Hunt +20% in Arid");
  });

  it("says every biome when none is named, since a null biome is not a missing one", () => {
    expect(describeSustenanceModifierGrant(sustenanceGrant({ biomeTypeId: null }))).toBe("Hunt +20% in every biome");
  });

  it("unscales a flat amount by a thousand, not by ten", () => {
    expect(describeSustenanceModifierGrant(sustenanceGrant({ resource: "Forage", flatValue: 5000, percentValue: 0 }))).toBe("Forage +5 in Arid");
  });

  it("joins both parts when both are set, so neither one hides the other", () => {
    expect(describeSustenanceModifierGrant(sustenanceGrant({ resource: "Forage", flatValue: 5000, percentValue: 200 }))).toBe("Forage +5 and +20% in Arid");
  });

  it("keeps a penalty's sign, because either part may be negative", () => {
    expect(describeSustenanceModifierGrant(sustenanceGrant({ resource: "Fish", percentValue: -150 }))).toBe("Fish -15% in Arid");
  });

  it("keeps a negative flat amount's sign too, not just a negative percent's", () => {
    expect(describeSustenanceModifierGrant(sustenanceGrant({ resource: "Fish", flatValue: -2000, percentValue: 0 }))).toBe("Fish -2 in Arid");
  });

  it("names a grant that carries no value at all, rather than leaving a hole in the sentence", () => {
    // The upsert and a check constraint both reject this, so it only reaches here from a row written before the constraint or by hand — which is the same
    // class of damage a dangling target is, and gets named the same way.
    expect(describeSustenanceModifierGrant(sustenanceGrant({ flatValue: 0, percentValue: 0 }))).toBe("Hunt in Arid — grant has no value");
  });

  it("keeps a fraction of a percent the scale allows", () => {
    expect(describeSustenanceModifierGrant(sustenanceGrant({ percentValue: 205 }))).toBe("Hunt +20.5% in Arid");
  });
});

// ─── Extraction efficiency grants ───────────────────────────────────────────────

describe("an extraction efficiency grant", () => {
  it("reads the flat part as percentage points", () => {
    expect(describeExtractionEfficiencyGrant(extractionGrant({ assetDisplayName: "Generic Log", flatValue: 950 }))).toBe("Generic Log extraction +95%");
  });

  it("marks the percent part as a share of the base, which the flat part is not", () => {
    expect(describeExtractionEfficiencyGrant(extractionGrant({ assetDisplayName: "Bone", flatValue: 0, percentValue: 100 }))).toBe(
      "Bone extraction +10% of base",
    );
  });

  it("joins both parts when both are set", () => {
    expect(describeExtractionEfficiencyGrant(extractionGrant({ assetDisplayName: "Bone", flatValue: 950, percentValue: 100 }))).toBe(
      "Bone extraction +95% and +10% of base",
    );
  });

  it("names a grant that carries no value at all", () => {
    expect(describeExtractionEfficiencyGrant(extractionGrant({ assetDisplayName: "Bone", flatValue: 0, percentValue: 0 }))).toBe(
      "Bone extraction — grant has no value",
    );
  });
});

// ─── Badges per technology ──────────────────────────────────────────────────────

describe("buildTechnologyGrantBadges", () => {
  it("gives one badge per grant, in target, sustenance, extraction order", () => {
    const badges = buildTechnologyGrantBadges([
      tech(1, {
        grants: [{ targetType: "Asset", targetId: 7, targetCode: "timber", targetDisplayName: "Timber", grantEffect: "Unlock" }],
        sustenanceModifierGrants: [sustenanceGrant(), sustenanceGrant({ resource: "Forage" })],
        extractionEfficiencyGrants: [extractionGrant()],
      }),
    ]);

    expect(badges.get(1)?.map((badge) => badge.kind)).toEqual(["unlock", "sustenance", "sustenance", "extraction"]);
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
    const badges = buildTechnologyGrantBadges([
      tech(1, { sustenanceModifierGrants: [sustenanceGrant({ biomeTypeId: "Arid" }), sustenanceGrant({ biomeTypeId: null })] }),
    ]);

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
    const badges = buildTechnologyGrantBadges([tech(1, { sustenanceModifierGrants: [sustenanceGrant()] })]);

    expect(badges.get(1)?.[0].label).toBe("Hunt +20% in Arid");
  });
});

// ─── The kind vocabulary ────────────────────────────────────────────────────────

describe("the kind vocabulary", () => {
  it("gives every kind a letter, so a square never depends on its colour alone", () => {
    for (const kind of ["unlock", "obsolete", "sustenance", "extraction"] as const) {
      expect(GRANT_BADGE_KINDS[kind].letter).toMatch(/^[A-Z]$/);
    }
  });

  it("describes every kind in words for the legend", () => {
    expect(GRANT_BADGE_KINDS.unlock.description).toBe("Unlocks something");
    expect(GRANT_BADGE_KINDS.obsolete.description).toBe("Retires something");
    expect(GRANT_BADGE_KINDS.sustenance.description).toBe("Sustenance modifier");
    expect(GRANT_BADGE_KINDS.extraction.description).toBe("Extraction efficiency");
  });
});
