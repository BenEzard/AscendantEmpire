import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import { getSettlementExpansionOrder, updateSettlementExpansionOrder } from "@/features/settlements/api/settlementExpansionOrderApi";
import type { SettlementTerritory, TerritoryTile } from "@/features/settlements/api/settlementTerritoryApi";

import TerritoryPage from "../TerritoryPage";

vi.mock("@/features/settlements/api/settlementExpansionOrderApi", () => ({
  getSettlementExpansionOrder: vi.fn(),
  updateSettlementExpansionOrder: vi.fn(),
}));

vi.mock("@/features/settlements/hooks/useSettlementTerritory", () => ({
  useSettlementTerritoryQuery: () => ({ data: TERRITORY, isError: false }),
}));

vi.mock("@/features/intelligence/hooks/useIntelligenceQueries", () => ({ useKnownStructuresQuery: () => ({ data: [] }) }));
vi.mock("@/features/map/hooks/useCampaignMapTiles", () => ({ usePlayerCampaignMapTilesQuery: () => ({ data: { tiles: [] } }) }));
vi.mock("@/features/map/hooks/usePlayerMapResources", () => ({ usePlayerMapResourcesQuery: () => ({ data: [] }) }));
vi.mock("@/features/map/hooks/useStructureDisplayInfo", () => ({ useStructureDisplayInfoQuery: () => ({ data: undefined }) }));
vi.mock("@/features/map/hooks/useUnitDisplayInfo", () => ({ useUnitDisplayInfoQuery: () => ({ data: undefined }) }));
vi.mock("@/hooks/useCampaignMapBiomes", () => ({ useCampaignMapBiomesQuery: () => ({ data: [] }) }));
vi.mock("@/hooks/useCampaignMapGeographies", () => ({ useCampaignMapGeographiesQuery: () => ({ data: [] }) }));

function tile(offsetX: number, offsetY: number): TerritoryTile {
  return {
    x: 10 + offsetX,
    y: 10 + offsetY,
    offsetX,
    offsetY,
    isTerritory: true,
    isExplored: true,
    isObserved: true,
    biomeType: "Grassland",
    geographyType: "Flat",
    rivers: null,
    ownerPlayerId: 2,
    isOccupied: false,
    structures: [],
    yields: null,
  };
}

const TERRITORY: SettlementTerritory = { settlementId: 5, originX: 10, originY: 10, tiles: [tile(0, 0), tile(1, 0), tile(0, 1)] };

const getOrderMock = vi.mocked(getSettlementExpansionOrder);
const updateOrderMock = vi.mocked(updateSettlementExpansionOrder);

function renderPage(settlementId: number | null = 5) {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <TerritoryPage gameId={1} playerId={2} settlementId={settlementId} />
    </QueryClientProvider>,
  );
}

async function openExpansionPlans() {
  await userEvent.click(screen.getByRole("button", { name: /Expansion Plans/ }));
}

function expansionRows(): string[] {
  return within(screen.getByRole("table", { name: "Expansion order" }))
    .getAllByRole("row")
    .slice(1)
    .map((row) => row.textContent ?? "");
}

async function selectTile(name: string) {
  await userEvent.click(screen.getByRole("button", { name }));
}

async function choose(name: string) {
  await userEvent.click(screen.getByRole("radio", { name }));
}

describe("TerritoryPage", () => {
  beforeEach(() => {
    getOrderMock.mockReset();
    updateOrderMock.mockReset();
    getOrderMock.mockResolvedValue({
      settlementId: 5,
      spareWorkers: 0,
      tiles: [
        { x: 10, y: 10, order: 1, status: "Harvested", selection: "Player" },
        { x: 10, y: 11, order: 2, status: "Planned", selection: "Player" },
      ],
    });
  });

  it("says so when no settlement is selected", () => {
    renderPage(null);

    expect(screen.getByText("No settlement is selected.")).toBeInTheDocument();
  });

  /** One view only: the grid and its resource table, with no tabs to switch between. */
  it("offers no tabs", () => {
    renderPage(null);

    expect(screen.queryByRole("tablist")).not.toBeInTheDocument();
  });

  /** The order is the settlement's, kept on the server, so reopening the page shows what was planned before. */
  it("numbers the tiles as the saved order says when it opens", async () => {
    renderPage();
    await openExpansionPlans();

    await waitFor(() => expect(expansionRows()).toEqual(["10, 101Harvested", "10, 112Planned"]));
  });

  /** A saved pick the settlement has since lost is not shown, so it is not sent either: otherwise every later save would be refused for a tile the player cannot see. */
  it("leaves a lost tile out of the save, as it is left out of the table", async () => {
    getOrderMock.mockResolvedValue({
      settlementId: 5,
      spareWorkers: 0,
      tiles: [
        { x: 10, y: 10, order: 1, status: "Harvested", selection: "Player" },
        { x: 12, y: 12, order: 2, status: "Planned", selection: "Player" },
        { x: 10, y: 11, order: 3, status: "Planned", selection: "Player" },
      ],
    });
    updateOrderMock.mockResolvedValue({ settlementId: 5, spareWorkers: 0, tiles: [] });

    renderPage();
    await openExpansionPlans();
    await waitFor(() => expect(expansionRows()).toHaveLength(2));

    await selectTile("Tile 11, 10");
    await choose("Work this tile");

    await waitFor(() =>
      expect(updateOrderMock).toHaveBeenCalledWith(5, {
        tiles: [
          { x: 10, y: 11 },
          { x: 11, y: 10 },
        ],
        excludedTiles: [],
      }),
    );
  });

  /** Looking at a tile must be safe, so nothing is saved until a choice is made for it. */
  it("shows a clicked tile's details and current choice without changing anything", async () => {
    renderPage();
    await openExpansionPlans();
    await waitFor(() => expect(expansionRows()).toHaveLength(2));

    await selectTile("Tile 10, 11, number 2");

    expect(screen.getByRole("button", { name: "Tile 10, 11, number 2" })).toHaveAttribute("aria-pressed", "true");
    expect(within(screen.getByRole("region", { name: "Selected tile" })).getByRole("heading")).toHaveTextContent("Tile 10, 11");
    expect(screen.getByRole("radio", { name: "Work this tile" })).toBeChecked();
    expect(updateOrderMock).not.toHaveBeenCalled();
  });

  /** Every choice saves the whole plan after the settlement's own tile, which always holds 1 and is never sent. */
  it("saves both lists, without the settlement tile, when a tile is excluded", async () => {
    updateOrderMock.mockResolvedValue({
      settlementId: 5,
      spareWorkers: 0,
      tiles: [
        { x: 10, y: 10, order: 1, status: "Harvested", selection: "Player" },
        { x: 10, y: 11, order: 2, status: "Planned", selection: "Player" },
        { x: 11, y: 10, order: null, status: "Planned", selection: "Excluded" },
      ],
    });

    renderPage();
    await openExpansionPlans();
    await waitFor(() => expect(expansionRows()).toHaveLength(2));

    await selectTile("Tile 11, 10");
    expect(screen.getByRole("radio", { name: "Let the game choose" })).toBeChecked();
    await choose("Don't use");

    await waitFor(() => expect(updateOrderMock).toHaveBeenCalledWith(5, { tiles: [{ x: 10, y: 11 }], excludedTiles: [{ x: 11, y: 10 }] }));
    expect(await screen.findByRole("list", { name: "Not used" })).toHaveTextContent("11, 10");
    expect(screen.getByRole("radio", { name: "Don't use" })).toBeChecked();
  });

  /** Spare workers alone may just mean the territory is full, which excluding nothing would not change. */
  it.each([
    { spareWorkers: 12, selection: "Excluded" as const, order: null, isShown: true },
    { spareWorkers: 0, selection: "Excluded" as const, order: null, isShown: false },
    { spareWorkers: 12, selection: "Player" as const, order: 2, isShown: false },
    { spareWorkers: 12, selection: "Auto" as const, order: 2, isShown: false },
  ])("explains spare workers only when there are some and a tile is excluded ($spareWorkers, $selection)", async ({ spareWorkers, selection, order, isShown }) => {
    getOrderMock.mockResolvedValue({
      settlementId: 5,
      spareWorkers,
      tiles: [
        { x: 10, y: 10, order: 1, status: "Harvested", selection: "Player" },
        { x: 10, y: 11, order, status: "Planned", selection },
      ],
    });

    renderPage();
    await openExpansionPlans();
    await screen.findByRole("button", { name: /^Tile 10, 11, / });

    expect(screen.queryByText(/Spare workers at the last harvest/) != null).toBe(isShown);
  });
});
