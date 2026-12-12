import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import ScienceAdvisorDialog from "../ScienceAdvisorDialog";
import { discovered, overview, researchable } from "./researchFixtures";

// The dialog shell, driven through its injected research position. That prop is the seam that makes this testable at
// all — there is no network mocking in this project, so the self-loading path is not exercised here. What is, is that
// the header reads correctly, the card grid is wired up, and the closed state stays closed.
//
// Deliberately not tested: the selection mutation. It calls the real api module, which would reach for the network, so
// the grid has its own test for the callback, and the end-to-end path is checked against the running app.

function renderDialog(overrides: Partial<React.ComponentProps<typeof ScienceAdvisorDialog>> = {}) {
  const onClose = vi.fn();

  // The dialog calls usePlayerResearchQuery unconditionally — switched off rather than skipped when a position is
  // injected — and useMutation besides, so it still needs a provider.
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });

  render(
    <QueryClientProvider client={queryClient}>
      <ScienceAdvisorDialog show onClose={onClose} research={overview([researchable(1), researchable(2)])} {...overrides} />
    </QueryClientProvider>,
  );

  return { onClose };
}

describe("with a research position", () => {
  it("renders a card per researchable technology", () => {
    renderDialog();

    expect(screen.getByTestId("research-card-1")).toBeInTheDocument();
    expect(screen.getByTestId("research-card-2")).toBeInTheDocument();
  });

  it("carries the cards on a tab titled Research Goals, counting them", () => {
    // PagedDialog prefixes every tab with its own number and renders the label, number and count as adjacent spans, so the accessible name
    // comes out as "1Research Goals(2)" with no separators. Anchored on the number rather than matching it, since which tab index this is belongs
    // to PagedDialog, and anchored at all so this cannot accidentally match a card's own "Research <technology>" button.
    renderDialog();

    expect(screen.getByRole("button", { name: /^\d+Research Goals\(2\)$/ })).toBeInTheDocument();
  });

  it("drops the count rather than showing a zero when nothing is researchable", () => {
    // "Research Goals (0)" would advertise a page with nothing on it; the tab still opens, and the grid explains why it is empty.
    renderDialog({ research: overview([]) });

    expect(screen.getByRole("button", { name: /^\d+Research Goals$/ })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^\d+Research Goals\(/ })).not.toBeInTheDocument();
    expect(screen.getByTestId("available-research-empty")).toBeInTheDocument();
  });

  it("names the current project above the grid", () => {
    // Answerable without reading every card, which is the point of stating it as well as marking it.
    renderDialog({
      research: overview([researchable(1, { isCurrentProject: true })], { currentTechnologyId: 1, currentTechnologyDisplayName: "Fire-Making" }),
    });

    expect(screen.getByTestId("science-advisor")).toHaveTextContent("Researching: Fire-Making");
  });

  it("says nothing is selected rather than leaving the line blank", () => {
    // A null current project is a real state — the one the end-turn research prompt exists for — so it is spelled out.
    renderDialog({ research: overview([researchable(1)]) });

    expect(screen.getByTestId("science-advisor")).toHaveTextContent("Researching: Nothing selected");
  });

  it("shows the banked directed points and the Round they were counted in", () => {
    renderDialog({ research: overview([researchable(1)], { unspentDirectedPoints: 1250, currentRoundNumber: 7 }) });

    expect(screen.getByTestId("science-advisor")).toHaveTextContent("1,250");
    expect(screen.getByTestId("science-advisor")).toHaveTextContent("Round 7");
  });
});

describe("accomplishments", () => {
  it("follows Research Goals with an uncounted Accomplishments tab that opens the table", async () => {
    renderDialog({ research: overview([researchable(1)], { discovered: [discovered(9, "Fire-Making", 4)] }) });

    const tabs = screen.getAllByRole("button", { name: /^\d+(Research Goals|Accomplishments)/ });
    expect(tabs.map((tab) => tab.textContent)).toEqual(["1Research Goals(1)", "2Accomplishments"]);

    await userEvent.click(tabs[1]);

    expect(tabs[1]).toHaveAttribute("aria-current", "page");
    expect(screen.getByTestId("accomplishment-9")).toHaveTextContent("Fire-Making");
  });

  it("gives each page its own scroll area, so a long page cannot lengthen the other's scroll", () => {
    renderDialog({ research: overview([researchable(1)], { discovered: [discovered(9, "Fire-Making", 4)] }) });

    const researchPage = screen.getByTestId("science-page-research");
    const accomplishmentsPage = screen.getByTestId("science-page-accomplishments");

    expect(researchPage).toContainElement(screen.getByTestId("available-research-grid"));
    expect(accomplishmentsPage).toContainElement(screen.getByTestId("accomplishments-table"));
    expect(researchPage).toHaveStyle({ height: "330px" });
    expect(accomplishmentsPage).toHaveStyle({ height: "330px" });
  });
});

describe("closing", () => {
  it("reports the close when the footer button is pressed", async () => {
    const { onClose } = renderDialog();

    await userEvent.click(screen.getByTestId("science-advisor-close"));

    expect(onClose).toHaveBeenCalledOnce();
  });

  it("renders nothing while hidden", () => {
    renderDialog({ show: false });

    expect(screen.queryByTestId("science-advisor")).not.toBeInTheDocument();
  });
});
