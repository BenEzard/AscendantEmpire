import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import { getSettlementBuildings, type SettlementBuildings, type SettlementBuildingType } from "@/features/settlements/api/settlementBuildingsApi";

import BuildingsPage from "../BuildingsPage";

vi.mock("@/features/settlements/api/settlementBuildingsApi", () => ({ getSettlementBuildings: vi.fn() }));

const getBuildingsMock = vi.mocked(getSettlementBuildings);

function building(overrides: Partial<SettlementBuildingType> = {}): SettlementBuildingType {
  return {
    buildingId: 1,
    name: "Village Centre",
    description: "The heart of the village.",
    imagePath: "/resources/other/hut.svg",
    footprint: 0,
    maxBuildPoints: 1400,
    maxHitPoints: 1000,
    doesAnUpgradeExist: false,
    numberInSettlement: 1,
    maxNumberInSettlement: 1,
    numberInGame: 3,
    maxNumberInGame: null,
    instances: [{ id: 50, currentBuildPoints: 1400, currentHitPoints: 1000, isAtMaxBuildPoints: true, isAtMaxHealth: true }],
    ...overrides,
  };
}

const HUT = building({
  buildingId: 2,
  name: "Hut",
  description: null,
  instances: [
    { id: 51, currentBuildPoints: 1399.9, currentHitPoints: 250, isAtMaxBuildPoints: false, isAtMaxHealth: false },
    { id: 52, currentBuildPoints: 1400, currentHitPoints: 1000, isAtMaxBuildPoints: true, isAtMaxHealth: true },
  ],
});

function buildings(overrides: Partial<SettlementBuildings> = {}): SettlementBuildings {
  return { settlementId: 5, maxFootprint: 20, currentFootprint: 4, buildings: [HUT, building()], ...overrides };
}

function page(settlementId: number | null) {
  return <BuildingsPage gameId={1} playerId={2} settlementId={settlementId} />;
}

function renderPage(settlementId: number | null = 5) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });

  return render(page(settlementId), { wrapper: ({ children }) => <QueryClientProvider client={client}>{children}</QueryClientProvider> });
}

function focusArea() {
  return within(screen.getByRole("complementary", { name: "Selected building" }));
}

describe("BuildingsPage", () => {
  beforeEach(() => {
    getBuildingsMock.mockReset();
    getBuildingsMock.mockResolvedValue(buildings());
  });

  it("says so when no settlement is selected", () => {
    renderPage(null);

    expect(screen.getByText("No settlement is selected.")).toBeInTheDocument();
    expect(getBuildingsMock).not.toHaveBeenCalled();
  });

  it("says it is loading until the buildings arrive", () => {
    getBuildingsMock.mockReturnValue(new Promise(() => {}));
    renderPage();

    expect(screen.getByText("Loading buildings…")).toBeInTheDocument();
  });

  it("says so when the buildings cannot be loaded", async () => {
    getBuildingsMock.mockRejectedValue(new Error("nope"));
    renderPage();

    expect(await screen.findByText("The settlement's buildings could not be loaded.")).toBeInTheDocument();
  });

  /** A settlement completed before buildings existed has none, and its footprint still matters. */
  it("says so when the settlement has no buildings, under its footprint", async () => {
    getBuildingsMock.mockResolvedValue(buildings({ currentFootprint: 0, buildings: [] }));
    renderPage();

    expect(await screen.findByText("This settlement has no buildings.")).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Summary" })).toHaveTextContent("0 / 20");
  });

  it("shows the footprint as a bar with the figures beside it", async () => {
    renderPage();

    const summary = await screen.findByRole("region", { name: "Summary" });

    expect(summary).toHaveTextContent("20%");
    expect(summary).toHaveTextContent("4 / 20");
  });

  it("shows one card per building type, however many of it stand", async () => {
    renderPage();

    expect(await screen.findAllByRole("button", { name: "Hut" })).toHaveLength(1);
    expect(screen.getByRole("button", { name: "Village Centre" }).querySelector("img")).toHaveAttribute("src", "/resources/other/hut.svg");
  });

  it("prompts for a selection until a building is selected", async () => {
    renderPage();
    const card = await screen.findByRole("button", { name: "Village Centre" });

    expect(focusArea().getByText("Select a building to see its details.")).toBeInTheDocument();

    await userEvent.click(card);

    expect(card).toHaveAttribute("aria-pressed", "true");
    expect(focusArea().getByRole("heading", { name: "Village Centre" })).toBeInTheDocument();
  });

  /** The empire's limit wins where there is one, and gold is what tells the two apart. */
  it.each([
    { maxNumberInSettlement: null, maxNumberInGame: null, text: "2 / *", limit: "*", isGold: false },
    { maxNumberInSettlement: 5, maxNumberInGame: null, text: "2 / 5", limit: "5", isGold: false },
    { maxNumberInSettlement: 5, maxNumberInGame: 8, text: "2 / 8", limit: "8", isGold: true },
    { maxNumberInSettlement: null, maxNumberInGame: 8, text: "2 / 8", limit: "8", isGold: true },
  ])("counts the settlement's buildings as $text for limits $maxNumberInSettlement and $maxNumberInGame", async ({ text, limit, isGold, ...limits }) => {
    getBuildingsMock.mockResolvedValue(buildings({ buildings: [building({ numberInSettlement: 2, ...limits })] }));
    renderPage();

    const count = within(await screen.findByRole("button", { name: "Village Centre" })).getByTestId("building-count");

    expect(count).toHaveTextContent(text);
    expect(within(count).getByText(limit).classList.contains("text-amber-600")).toBe(isGold);
  });

  it.each([
    { doesAnUpgradeExist: true, label: "Upgrade available", colour: "text-yellow-500" },
    { doesAnUpgradeExist: false, label: "No upgrade available", colour: "text-slate-300" },
  ])("shows the upgrade icon as '$label'", async ({ doesAnUpgradeExist, label, colour }) => {
    getBuildingsMock.mockResolvedValue(buildings({ buildings: [building({ doesAnUpgradeExist })] }));
    renderPage();

    const card = await screen.findByRole("button", { name: "Village Centre" });

    expect(within(card).getByRole("img", { name: label })).toHaveClass(colour);
  });

  /** Rounded down, so the unfinished hut must not read 1,400 / 1,400. */
  it("shows build points for an unfinished building and health for a finished one", async () => {
    renderPage();
    await userEvent.click(await screen.findByRole("button", { name: "Hut" }));

    const [first, second] = focusArea().getAllByRole("listitem");

    expect(first).toHaveTextContent("Build points1,399 / 1,400");
    expect(first).not.toHaveTextContent("Health");
    expect(second).toHaveTextContent("Health1,000 / 1,000");
    expect(second).not.toHaveTextContent("Build points");
  });

  it("drops the selection when the page moves to another settlement", async () => {
    const { rerender } = renderPage();
    await userEvent.click(await screen.findByRole("button", { name: "Hut" }));

    rerender(page(6));

    expect(await screen.findByText("Select a building to see its details.")).toBeInTheDocument();
  });
});
