import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen } from "@testing-library/react";

import TerritoryPage from "../TerritoryPage";

// No settlement, so nothing is fetched: the grid and the table have their own tests.
function renderPage() {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <TerritoryPage gameId={1} playerId={2} settlementId={null} />
    </QueryClientProvider>,
  );
}

describe("TerritoryPage", () => {
  it("says so when no settlement is selected", () => {
    renderPage();

    expect(screen.getByText("No settlement is selected.")).toBeInTheDocument();
  });

  /** One view only: the grid and its resource table, with no tabs to switch between. */
  it("offers no tabs", () => {
    renderPage();

    expect(screen.queryByRole("tablist")).not.toBeInTheDocument();
  });
});
