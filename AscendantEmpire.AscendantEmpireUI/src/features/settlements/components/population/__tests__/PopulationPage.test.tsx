import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, within } from "@testing-library/react";

import { getSettlementPopulation } from "@/features/settlements/api/settlementPopulationApi";

import PopulationPage from "../PopulationPage";

vi.mock("@/features/settlements/api/settlementPopulationApi", () => ({ getSettlementPopulation: vi.fn() }));

const getPopulationMock = vi.mocked(getSettlementPopulation);

function renderPage(settlementId: number | null = 5) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });

  return render(<PopulationPage gameId={1} playerId={2} settlementId={settlementId} />, {
    wrapper: ({ children }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>,
  });
}

function rowTexts(): string[][] {
  return screen
    .getAllByRole("row")
    .slice(1)
    .map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent ?? ""));
}

describe("PopulationPage", () => {
  beforeEach(() => {
    getPopulationMock.mockReset();
  });

  /** Births and arrivals are separate columns, so it is clear where new people came from. */
  it("lists each round's births and arrivals apart", async () => {
    getPopulationMock.mockResolvedValue({
      settlementId: 5,
      rounds: [
        { roundNumber: 8, births: 4, arrivals: 5 },
        { roundNumber: 7, births: 3, arrivals: 0 },
      ],
    });

    renderPage();

    await screen.findByRole("table");
    expect(screen.getAllByRole("columnheader").map((header) => header.textContent)).toEqual(["Round", "Births", "Arrivals"]);
    expect(rowTexts()).toEqual([
      ["8", "4", "5"],
      ["7", "3", "0"],
    ]);
  });

  /** A settlement completed this round has had no meal, so there is nothing to list yet. */
  it("says so when no round has been recorded", async () => {
    getPopulationMock.mockResolvedValue({ settlementId: 5, rounds: [] });

    renderPage();

    expect(await screen.findByText("No births or arrivals have been recorded yet.")).toBeInTheDocument();
  });

  /** With no settlement there is nothing to read, so the page says so rather than asking the API. */
  it("says so when no settlement is selected", () => {
    renderPage(null);

    expect(screen.getByText("No settlement is selected.")).toBeInTheDocument();
    expect(getPopulationMock).not.toHaveBeenCalled();
  });

  it("says so when the population could not be loaded", async () => {
    getPopulationMock.mockRejectedValue(new Error("boom"));

    renderPage();

    expect(await screen.findByText("The settlement's population could not be loaded.")).toBeInTheDocument();
  });
});
