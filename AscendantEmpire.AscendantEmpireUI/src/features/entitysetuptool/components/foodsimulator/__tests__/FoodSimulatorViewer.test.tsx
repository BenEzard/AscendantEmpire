// The API modules are mocked rather than the hooks, so what is pinned is the request the page actually sends.

import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";

import type { Biome } from "@/types/map/Biome";
import type { Geography } from "@/types/map/Geography";
import type { FoodSimulationRequest, FoodSimulationRound, FoodSimulatorValues } from "../../../api/foodSimulatorApi";
import FoodSimulatorViewer from "../FoodSimulatorViewer";

const getFoodSimulatorValues = vi.hoisted(() => vi.fn());
const compareFoodSimulation = vi.hoisted(() => vi.fn());
const getCampaignMapBiomes = vi.hoisted(() => vi.fn());
const getCampaignMapGeographies = vi.hoisted(() => vi.fn());

vi.mock("../../../api/foodSimulatorApi", () => ({ getFoodSimulatorValues, compareFoodSimulation }));
vi.mock("@/api/biomesApi", () => ({ getCampaignMapBiomes, putCampaignMapBiomes: vi.fn() }));
vi.mock("@/api/geographiesApi", () => ({ getCampaignMapGeographies, putCampaignMapGeographies: vi.fn() }));
vi.mock("@/features/mapgallery/hooks/useMapResourceCatalogue", () => ({
  useMapResourceCatalogueQuery: () => ({ data: [{ types: [{ id: 7, displayName: "Berries", distributionScenarios: [] }] }], error: null }),
}));
vi.mock("../../../hooks/useTechnologyCatalogue", () => ({
  useTechnologyCatalogue: () => ({ data: [{ id: 11, displayName: "Fishing Nets" }], error: null }),
}));
vi.mock("../../../api/assetApi", () => ({ getAssetOptions: () => Promise.resolve([{ id: 3, displayName: "Forage" }]) }));

const VALUES: FoodSimulatorValues = {
  maxRounds: 50,
  settlerSpawnSize: 87,
  schedulableTechnologyIds: [11],
  biomes: [
    { biomeType: "Grassland", regenerationPercent: 25, labourRequirement: 40, baseYields: [{ resource: "Forage", amount: 90 }] },
    { biomeType: "Forest", regenerationPercent: 20, labourRequirement: 30, baseYields: [{ resource: "Hunt", amount: 60 }] },
  ],
  mapResourceTypes: [
    {
      id: 7,
      code: "berries",
      isDistribution: false,
      yields: [{ assetId: 3, amountPerUnit: 2 }],
      habitats: [{ biomeType: "Forest", geographyType: null, maximumQuantity: 500, growthPercent: 5 }],
    },
  ],
  villageBuildPoints: 400,
  foodPerNewPerson: 5,
  growthCapPercent: 3,
  starvationSeverityPercent: 30,
  rations: [{ ration: "Full", productivityPercent: 100, fertilityPercent: 100 }],
  riverPercentPerEdge: 10,
  takeRates: [{ method: "Gather", percent: 10 }],
  villageHealingPercent: 10,
  wildHealingPercent: 5,
  goldenAgeLengthInRounds: 10,
  goldenAgeGrowthCapPercent: 6,
  goldenAgeNewcomersPerRound: 5,
};

const LAND = { isWater: false, isTraversable: true, isPaintableOnCampaignMap: true, canBeElevated: true };
const BIOMES = [
  { ...LAND, biomeType: "Grassland", name: "Grassland" },
  { ...LAND, biomeType: "Forest", name: "Forest" },
] as Biome[];
const GEOGRAPHIES: Geography[] = [
  {
    campaignMapGeographyType: "Flat",
    name: "Flat",
    relativeElevation: 0,
    movementCost: 1,
    isWater: false,
    isTraversable: true,
    isPaintableOnCampaignMap: true,
  },
];

function buildRound(healthy: number): FoodSimulationRound {
  return {
    roundNumber: 1,
    healthy,
    injured: 0,
    deaths: 0,
    births: 0,
    healed: 0,
    joined: 0,
    foodEaten: 0,
    foodProduced: 0,
    foodWasted: 0,
    foodHeld: 0,
    surplus: null,
    spareWorkers: 0,
    tilesWorked: 0,
    buildProgress: 0,
  };
}

async function renderPage() {
  getFoodSimulatorValues.mockResolvedValue(VALUES);
  getCampaignMapBiomes.mockResolvedValue(BIOMES);
  getCampaignMapGeographies.mockResolvedValue(GEOGRAPHIES);
  compareFoodSimulation.mockReset();
  compareFoodSimulation.mockResolvedValue({
    current: { outcome: "Starved", villageFinishedOnRound: null, rounds: [buildRound(0)] },
    trial: { outcome: "VillageFinished", villageFinishedOnRound: 9, rounds: [buildRound(123)] },
  });

  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });

  render(
    <QueryClientProvider client={queryClient}>
      <FoodSimulatorViewer onClose={vi.fn()} />
    </QueryClientProvider>,
  );

  await screen.findByRole("button", { name: "Run" });

  return userEvent.setup();
}

const enter = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const sentRequest = () => compareFoodSimulation.mock.calls[0][0] as FoodSimulationRequest;

describe("FoodSimulatorViewer", () => {
  it("sends the scenario entered, with technologies in it and changed values and modifiers in the trial", async () => {
    const user = await renderPage();

    enter("Starting Forage", "250");
    enter("Founds on Turn", "3");
    await user.click(screen.getByRole("button", { name: /^Tile 1-1/ }));
    await user.selectOptions(screen.getByLabelText("Biome"), "Forest");
    await user.selectOptions(screen.getByLabelText("River east"), "Large");
    await user.selectOptions(screen.getByLabelText("Add a patch"), "Berries");

    await user.click(screen.getByRole("tab", { name: "Trial values" }));
    enter("Grassland: Base Forage", "120");

    await user.click(screen.getByRole("tab", { name: "Technology" }));
    await user.selectOptions(screen.getByLabelText("Add a technology"), "Fishing Nets");
    enter("Fishing Nets: From Round", "4");
    await user.click(screen.getByRole("button", { name: "Add a modifier" }));
    enter("Modifier 1: Percent", "50");
    await user.click(screen.getByRole("button", { name: "Add a modifier" }));
    await user.selectOptions(screen.getByLabelText("Modifier 2: Changes"), "MapResource yield");
    enter("Modifier 2: Up to percent", "10");

    await user.click(screen.getByRole("button", { name: "Run" }));
    await waitFor(() => expect(compareFoodSimulation).toHaveBeenCalled());

    const { scenario, trial } = sentRequest();

    expect(scenario).toMatchObject({ startingTroops: 87, startingForage: 250, foundOnRound: 3, technologies: [{ technologyId: 11, fromRound: 4 }] });
    expect(scenario.foundingTile.biome).toBe("Grassland");
    expect(scenario.surroundingTiles).toHaveLength(8);
    expect(scenario.surroundingTiles[0]).toMatchObject({
      biome: "Forest",
      rivers: { east: "Large" },
      patches: [{ mapResourceTypeId: 7, quantity: 500 }],
    });
    expect(scenario.surroundingTiles[1].rivers.west).toBe("Large");
    expect(trial.biomes).toEqual([{ biomeType: "Grassland", baseYields: [{ resource: "Forage", amount: 120 }] }]);
    expect(trial.yieldModifiers).toEqual([{ fromRound: 1, resource: "Forage", biome: null, flat: 0, percent: 50 }]);
    expect(trial.patchYieldModifiers).toEqual([{ fromRound: 1, mapResourceTypeId: 7, biome: null, geography: null, maximumBonusPercent: 10 }]);
  });

  it("shows both results, and marks them out of date once an input changes", async () => {
    const user = await renderPage();

    await user.click(screen.getByRole("button", { name: "Run" }));

    const trial = within(await screen.findByRole("region", { name: "Trial values" }));
    const current = within(screen.getByRole("region", { name: "Current values" }));

    expect(current.getByText("No")).toBeInTheDocument();
    expect(current.getByText("Never")).toBeInTheDocument();
    expect(trial.getByText("Yes")).toBeInTheDocument();
    expect(trial.getByText("Round 9")).toBeInTheDocument();
    expect(trial.getByText("123")).toBeInTheDocument();
    expect(screen.queryByText(/out of date/)).not.toBeInTheDocument();

    enter("Starting Forage", "10");

    expect(screen.getByText(/out of date/)).toBeInTheDocument();
  });

  it("drops a trial value that is reset, so it is not sent", async () => {
    const user = await renderPage();

    await user.click(screen.getByRole("tab", { name: "Trial values" }));
    enter("Food per new person", "9");
    expect(screen.getByRole("tab", { name: "Trial values (1 changed)" })).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Reset Food per new person" }));
    await user.click(screen.getByRole("button", { name: "Run" }));
    await waitFor(() => expect(compareFoodSimulation).toHaveBeenCalled());

    expect(sentRequest().trial).not.toHaveProperty("foodPerNewPerson");
  });

  it("shows the server's reason when a scenario is refused", async () => {
    const user = await renderPage();
    compareFoodSimulation.mockRejectedValue(new Error("A village must be founded on land."));

    await user.click(screen.getByRole("button", { name: "Run" }));

    expect(await screen.findByText("A village must be founded on land.")).toBeInTheDocument();
  });
});
