import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen } from "@testing-library/react";

import { getSettlementStockpile, type SettlementHolding } from "@/features/settlements/api/settlementStockpileApi";

import StockpilePage from "../StockpilePage";

vi.mock("@/features/settlements/api/settlementStockpileApi", () => ({ getSettlementStockpile: vi.fn() }));
// The graph has its own tests.
vi.mock("../AssetInputsGraph", () => ({ default: () => null }));

const getStockpileMock = vi.mocked(getSettlementStockpile);

function holding(overrides: Partial<SettlementHolding> = {}): SettlementHolding {
  return {
    assetId: 1,
    assetCode: "ConstructionMaterials.Wood.Logs.OakLog",
    displayName: "Oak Log",
    iconPath: "",
    assetGrade: "None",
    assetGroupId: null,
    quantity: 4,
    ...overrides,
  };
}

function renderPage(settlementId: number | null = 5) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });

  return render(<StockpilePage gameId={1} playerId={2} settlementId={settlementId} />, {
    wrapper: ({ children }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>,
  });
}

function tickerLabels(container: HTMLElement): string[] {
  return [...container.querySelectorAll(".asset-ticker")].map((ticker) => ticker.getAttribute("aria-label") ?? "");
}

describe("StockpilePage", () => {
  beforeEach(() => {
    getStockpileMock.mockReset();
  });

  /** One grid ordered by name, with no category or group headings to order by. */
  it("lists the assets alphabetically by name", async () => {
    getStockpileMock.mockResolvedValue([
      holding({ assetCode: "Stone", displayName: "Stone", quantity: 2 }),
      holding({ assetCode: "Bone", displayName: "Bone", quantity: 3 }),
      holding({ assetCode: "Oak", displayName: "Oak Log", quantity: 4 }),
    ]);

    const { container } = renderPage();

    await screen.findByRole("button", { name: "Bone: 3" });
    expect(tickerLabels(container)).toEqual(["Bone: 3", "Oak Log: 4", "Stone: 2"]);
  });

  /** Every grade of a graded asset shares one name, so grade has to break the tie or the order would be whatever the API sent. */
  it("orders the grades of one asset Low, Medium, High", async () => {
    getStockpileMock.mockResolvedValue([
      holding({ assetCode: "Sword.High", displayName: "Sword", assetGrade: "High", quantity: 3 }),
      holding({ assetCode: "Sword.Low", displayName: "Sword", assetGrade: "Low", quantity: 1 }),
      holding({ assetCode: "Sword.Medium", displayName: "Sword", assetGrade: "Medium", quantity: 2 }),
    ]);

    const { container } = renderPage();

    await screen.findByRole("button", { name: "Sword: 1" });
    expect(tickerLabels(container)).toEqual(["Sword: 1", "Sword: 2", "Sword: 3"]);
  });

  /** With no settlement there is nothing to read, so the page says so rather than asking the API. */
  it("says so when no settlement is selected", () => {
    renderPage(null);

    expect(screen.getByText("No settlement is selected.")).toBeInTheDocument();
    expect(getStockpileMock).not.toHaveBeenCalled();
  });

  it("says it is loading while the read is in flight", () => {
    getStockpileMock.mockReturnValue(new Promise(() => {}));

    renderPage();

    expect(screen.getByText("Loading assets…")).toBeInTheDocument();
  });

  it("says so when the assets could not be loaded", async () => {
    getStockpileMock.mockRejectedValue(new Error("boom"));

    renderPage();

    expect(await screen.findByText("The settlement's assets could not be loaded.")).toBeInTheDocument();
  });

  /** An empty bank reads as a settlement holding nothing, not as a page still loading. */
  it("says so when the settlement holds nothing", async () => {
    getStockpileMock.mockResolvedValue([]);

    renderPage();

    expect(await screen.findByText("This settlement holds no assets.")).toBeInTheDocument();
  });
});
