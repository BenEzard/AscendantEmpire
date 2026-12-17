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

function tileAt(offset: string): HTMLElement {
  return screen.getAllByTestId("territory-tile").find((element) => element.dataset.offset === offset)!;
}

describe("TerritoryPage", () => {
  beforeEach(() => {
    getOrderMock.mockReset();
    updateOrderMock.mockReset();
    getOrderMock.mockResolvedValue({
      settlementId: 5,
      tiles: [
        { x: 10, y: 10, order: 1, status: "Harvested" },
        { x: 10, y: 11, order: 2, status: "Planned" },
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
      tiles: [
        { x: 10, y: 10, order: 1, status: "Harvested" },
        { x: 12, y: 12, order: 2, status: "Planned" },
        { x: 10, y: 11, order: 3, status: "Planned" },
      ],
    });
    updateOrderMock.mockResolvedValue({ settlementId: 5, tiles: [] });

    renderPage();
    await openExpansionPlans();
    await waitFor(() => expect(expansionRows()).toHaveLength(2));

    await userEvent.click(tileAt("1,0"));

    await waitFor(() =>
      expect(updateOrderMock).toHaveBeenCalledWith(5, [
        { x: 10, y: 11 },
        { x: 11, y: 10 },
      ]),
    );
  });

  /** Every click saves the whole list after the settlement's own tile, which always holds 1 and is never sent. */
  it("saves the whole order, without the settlement tile, when a tile is clicked", async () => {
    updateOrderMock.mockImplementation(async (_settlementId, tiles) => ({
      settlementId: 5,
      tiles: [{ x: 10, y: 10, order: 1, status: "Harvested" }, ...tiles.map((t, index) => ({ ...t, order: index + 2, status: "Planned" as const }))],
    }));

    renderPage();
    await openExpansionPlans();
    await waitFor(() => expect(expansionRows()).toHaveLength(2));

    await userEvent.click(tileAt("1,0"));

    await waitFor(() =>
      expect(updateOrderMock).toHaveBeenCalledWith(5, [
        { x: 10, y: 11 },
        { x: 11, y: 10 },
      ]),
    );
    await waitFor(() => expect(expansionRows()).toEqual(["10, 101Harvested", "10, 112Planned", "11, 103Planned"]));
  });
});
