import { TILE_RESOURCE_LABELS } from "@/util/tileResourceLabels";
import type { FoodSimulationTile, FoodSimulationTrial, FoodSimulatorValues, Ration } from "../api/foodSimulatorApi";
import { findHabitat } from "./foodSimulatorLand";

/** Where a lasting change to a value is made. */
export type TrialFieldSource = "Biome Manager" | "MapResource Type Manager" | "Seed" | "Code";

/** One value a trial can change. */
export interface TrialField {
  key: string;
  label: string;
  /** Heads the fields that share it, such as a Biome's name. */
  group?: string;
  current: number;
  unit?: "%";
  isWhole?: boolean;
  source: TrialFieldSource;
  /** False where nothing in the scenario uses it, so changing it would do nothing. */
  isInScenario: boolean;
  write: (trial: FoodSimulationTrial, value: number) => void;
}

export interface TrialSection {
  key: string;
  title: string;
  isOpenAtFirst: boolean;
  fields: TrialField[];
}

/** The values changed from the game's own, by field key. */
export type TrialChanges = Record<string, number>;

export const RATION_LABELS: Record<Ration, string> = {
  Quarter: "Quarter",
  Half: "Half",
  ThreeQuarters: "Three quarters",
  Full: "Full",
  Generous: "Generous",
};

export interface TrialFieldNames {
  biome: (biomeType: string) => string;
  mapResource: (id: number) => string;
  asset: (id: number) => string;
}

export function emptyTrial(): FoodSimulationTrial {
  return {
    biomes: [],
    mapResourceTypes: [],
    rations: [],
    takeRates: [],
    yieldModifiers: [],
    labourModifiers: [],
    takeRateModifiers: [],
    patchYieldModifiers: [],
  };
}

function findOrAdd<T>(list: T[], matches: (item: T) => boolean, create: () => T): T {
  const existing = list.find(matches);

  if (existing !== undefined) {
    return existing;
  }

  const created = create();
  list.push(created);

  return created;
}

/** Every value a trial can change, in the order the page shows them. */
export function buildTrialSections(values: FoodSimulatorValues, tiles: FoodSimulationTile[], names: TrialFieldNames): TrialSection[] {
  const biomeFields = values.biomes.flatMap((biome): TrialField[] => {
    const biomeTiles = tiles.filter((tile) => tile.biome === biome.biomeType);
    const hasRiver = biomeTiles.some((tile) => Object.values(tile.rivers).some((width) => width !== "None"));
    const common = { group: names.biome(biome.biomeType), isInScenario: biomeTiles.length > 0 };
    const key = `biome.${biome.biomeType}`;
    const change = (trial: FoodSimulationTrial) =>
      findOrAdd(
        trial.biomes,
        (item) => item.biomeType === biome.biomeType,
        () => ({ biomeType: biome.biomeType, baseYields: [] }),
      );

    return [
      ...biome.baseYields.map(
        ({ resource, amount }): TrialField => ({
          ...common,
          key: `${key}.${resource}`,
          label: `Base ${TILE_RESOURCE_LABELS[resource]}`,
          current: amount,
          isInScenario: resource === "RiverFish" ? hasRiver : common.isInScenario,
          source: "Biome Manager",
          write: (trial, value) => change(trial).baseYields.push({ resource, amount: value }),
        }),
      ),
      ...(biome.regenerationPercent === null
        ? []
        : [
            {
              ...common,
              key: `${key}.regeneration`,
              label: "Regeneration a Round",
              current: biome.regenerationPercent,
              unit: "%" as const,
              source: "Biome Manager" as const,
              write: (trial: FoodSimulationTrial, value: number) => {
                change(trial).regenerationPercent = value;
              },
            },
          ]),
      {
        ...common,
        key: `${key}.labour`,
        label: "Labour requirement",
        current: biome.labourRequirement,
        isWhole: true,
        source: "Seed",
        write: (trial, value) => {
          change(trial).labourRequirement = value;
        },
      },
    ];
  });

  const mapResourceFields = values.mapResourceTypes.flatMap((type): TrialField[] => {
    const tilesWithPatch = tiles.filter((tile) => tile.patches.some((patch) => patch.mapResourceTypeId === type.id));
    const habitatsInScenario = new Set(tilesWithPatch.map((tile) => findHabitat(type, tile)));
    const common = { group: names.mapResource(type.id), source: "MapResource Type Manager" as const };
    const change = (trial: FoodSimulationTrial) =>
      findOrAdd(
        trial.mapResourceTypes,
        (item) => item.mapResourceTypeId === type.id,
        () => ({ mapResourceTypeId: type.id, amountsPerUnit: [], habitats: [] }),
      );

    return [
      // A Distribution's patches hold Assets directly, so nothing multiplies them.
      ...(type.isDistribution ? [] : type.yields).map(
        ({ assetId, amountPerUnit }): TrialField => ({
          ...common,
          key: `resource.${type.id}.asset.${assetId}`,
          label: `${names.asset(assetId)} per unit`,
          current: amountPerUnit,
          isInScenario: tilesWithPatch.length > 0,
          write: (trial, value) => change(trial).amountsPerUnit.push({ assetId, amount: value }),
        }),
      ),
      ...type.habitats.flatMap((habitat): TrialField[] => {
        const place = habitat.geographyType === null ? names.biome(habitat.biomeType) : `${names.biome(habitat.biomeType)}, ${habitat.geographyType}`;
        const key = `resource.${type.id}.habitat.${habitat.biomeType}.${habitat.geographyType ?? "any"}`;
        const isInScenario = habitatsInScenario.has(habitat);
        const changeHabitat = (trial: FoodSimulationTrial) =>
          findOrAdd<FoodSimulationTrial["mapResourceTypes"][number]["habitats"][number]>(
            change(trial).habitats,
            (item) => item.biomeType === habitat.biomeType && item.geographyType === habitat.geographyType,
            () => ({ biomeType: habitat.biomeType, geographyType: habitat.geographyType }),
          );

        return [
          {
            ...common,
            key: `${key}.maximum`,
            label: `Maximum quantity (${place})`,
            current: habitat.maximumQuantity,
            isInScenario,
            write: (trial, value) => {
              changeHabitat(trial).maximumQuantity = value;
            },
          },
          {
            ...common,
            key: `${key}.growth`,
            label: `Growth a Round (${place})`,
            current: habitat.growthPercent,
            unit: "%",
            isInScenario,
            write: (trial, value) => {
              changeHabitat(trial).growthPercent = value;
            },
          },
        ];
      }),
    ];
  });

  type PlainKey = {
    [Key in keyof FoodSimulationTrial & keyof FoodSimulatorValues]: FoodSimulatorValues[Key] extends number ? Key : never;
  }[keyof FoodSimulationTrial & keyof FoodSimulatorValues];

  const plain = (key: PlainKey, label: string, options: Partial<Pick<TrialField, "unit" | "isWhole" | "source">> = {}): TrialField => ({
    key,
    label,
    current: values[key],
    source: "Code",
    isInScenario: true,
    write: (trial, value) => {
      trial[key] = value;
    },
    ...options,
  });

  const rationFields = values.rations.flatMap(({ ration, productivityPercent, fertilityPercent }): TrialField[] => {
    const common = { group: RATION_LABELS[ration], unit: "%" as const, source: "Code" as const, isInScenario: true };
    const change = (trial: FoodSimulationTrial) =>
      findOrAdd<FoodSimulationTrial["rations"][number]>(
        trial.rations,
        (item) => item.ration === ration,
        () => ({ ration }),
      );

    return [
      {
        ...common,
        key: `ration.${ration}.productivity`,
        label: "Productivity",
        current: productivityPercent,
        write: (trial, value) => {
          change(trial).productivityPercent = value;
        },
      },
      {
        ...common,
        key: `ration.${ration}.fertility`,
        label: "Fertility",
        current: fertilityPercent,
        write: (trial, value) => {
          change(trial).fertilityPercent = value;
        },
      },
    ];
  });

  return [
    { key: "biomes", title: "Biomes", isOpenAtFirst: true, fields: biomeFields },
    {
      key: "growth",
      title: "Growth and starvation",
      isOpenAtFirst: true,
      fields: [
        plain("foodPerNewPerson", "Food per new person", { isWhole: true }),
        plain("growthCapPercent", "Growth cap a Round", { unit: "%" }),
        plain("starvationSeverityPercent", "Starvation severity", { unit: "%" }),
      ],
    },
    { key: "mapResources", title: "MapResources", isOpenAtFirst: false, fields: mapResourceFields },
    {
      key: "takeRates",
      title: "Take rates",
      isOpenAtFirst: false,
      fields: values.takeRates.map(({ method, percent }) => ({
        key: `takeRate.${method}`,
        label: method,
        current: percent,
        unit: "%",
        source: "Code",
        isInScenario: true,
        write: (trial, value) => trial.takeRates.push({ method, percent: value }),
      })),
    },
    {
      key: "rivers",
      title: "Rivers",
      isOpenAtFirst: false,
      fields: [
        plain("riverPercentPerEdge", "Bonus for each river edge", { unit: "%" }),
      ],
    },
    { key: "rations", title: "Rations", isOpenAtFirst: false, fields: rationFields },
    {
      key: "building",
      title: "Building the village",
      isOpenAtFirst: false,
      fields: [plain("villageBuildPoints", "Village build points", { source: "Seed" })],
    },
    {
      key: "healing",
      title: "Healing",
      isOpenAtFirst: false,
      fields: [
        plain("villageHealingPercent", "In the village", { unit: "%" }),
        plain("wildHealingPercent", "Settler on unowned land", { unit: "%" }),
      ],
    },
    {
      key: "goldenAge",
      title: "Golden age",
      isOpenAtFirst: false,
      fields: [
        plain("goldenAgeLengthInRounds", "Length in Rounds", { isWhole: true }),
        plain("goldenAgeGrowthCapPercent", "Growth cap a Round", { unit: "%" }),
        plain("goldenAgeNewcomersPerRound", "Newcomers a Round", { isWhole: true }),
      ],
    },
  ];
}

export function buildTrial(sections: TrialSection[], changes: TrialChanges): FoodSimulationTrial {
  const trial = emptyTrial();

  for (const field of sections.flatMap((section) => section.fields)) {
    if (field.key in changes) {
      field.write(trial, changes[field.key]);
    }
  }

  return trial;
}
