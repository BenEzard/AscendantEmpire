import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import ForcesPage from "../ForcesPage";

vi.mock("@/features/game/advisors/military/militaryApi", () => ({ getOrganisationTags: async () => [], getOrganisationStructure: vi.fn() }));
vi.mock("@/features/unitdesign/api/templatesApi", () => ({ getPlayerTemplates: async () => [] }));

function renderPage() {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <ForcesPage gameId={1} playerId={2} settlementId={7} onUnitRecruited={vi.fn()} />
    </QueryClientProvider>,
  );
}

describe("ForcesPage", () => {
  /** One at a time, as on the Territory page. */
  it("folds the open section away when another is opened", async () => {
    renderPage();

    await userEvent.click(screen.getByRole("button", { name: "Defenders" }));

    expect(screen.getByRole("button", { name: "Recruitment" })).toHaveAttribute("aria-expanded", "false");
    expect(screen.getByRole("button", { name: "Defenders" })).toHaveAttribute("aria-expanded", "true");
  });

  /** Both tiles share one dialog, so each must tell it which kind it was opened for; only a Command has a hierarchy. */
  it.each([
    { tile: "Recruit Unit", hierarchyCount: 0 },
    { tile: "Recruit Command", hierarchyCount: 1 },
  ])("opens the create dialog with the sections $tile needs", async ({ tile, hierarchyCount }) => {
    renderPage();

    await userEvent.click(screen.getByRole("button", { name: tile }));

    expect(screen.getByRole("button", { name: "Recruitment Options" })).toHaveAttribute("aria-expanded", "true");
    expect(screen.queryAllByRole("button", { name: "Hierarchy" })).toHaveLength(hierarchyCount);
  });

  /** The Settlement Manager beneath listens on the window for Escape and page numbers, and must not hear them. */
  it("closes only the create dialog on Escape", async () => {
    const onWindowKeyDown = vi.fn();
    window.addEventListener("keydown", onWindowKeyDown);
    renderPage();

    await userEvent.click(screen.getByRole("button", { name: "Recruit Unit" }));
    await userEvent.keyboard("1{Escape}");
    window.removeEventListener("keydown", onWindowKeyDown);

    expect(screen.queryByRole("button", { name: "Recruitment Options" })).not.toBeInTheDocument();
    expect(onWindowKeyDown).not.toHaveBeenCalled();
  });
});
