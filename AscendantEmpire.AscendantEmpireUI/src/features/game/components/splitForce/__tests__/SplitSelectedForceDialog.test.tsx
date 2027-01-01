import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen } from "@testing-library/react";

import type { ObservedForceTile } from "@/features/map/components/TileTypes";

import SplitSelectedForceDialog from "../SplitSelectedForceDialog";
import { INFANTRY_TEMPLATE_ID, SETTLER_TEMPLATE_ID, fieldUnit, mockOrganisations } from "./splitFormationsFixtures";

const { getPlayerTemplates, getOrganisationTags, getOrganisationStructure, getSplitForceOptions } = vi.hoisted(() => ({
  getPlayerTemplates: vi.fn(),
  getOrganisationTags: vi.fn(),
  getOrganisationStructure: vi.fn(),
  getSplitForceOptions: vi.fn(),
}));

vi.mock("@/features/unitdesign/api/templatesApi", () => ({ getPlayerTemplates }));
vi.mock("@/features/game/advisors/military/militaryApi", () => ({ getOfficerRanks: async () => [], getOrganisationTags, getOrganisationStructure }));
vi.mock("@/features/game/api/splitForceApi", () => ({ getSplitForceOptions, splitForce: vi.fn(), splitFormations: vi.fn() }));

const SETTLERS = fieldUnit({ id: 2, unitTemplateId: SETTLER_TEMPLATE_ID, healthyTroops: 50, initialStrength: 50 });
const PLATOON = fieldUnit({ id: 1, unitTemplateId: INFANTRY_TEMPLATE_ID, healthyTroops: 50, initialStrength: 50 });

function renderDialog(units: readonly ObservedForceTile[]) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });

  render(
    <QueryClientProvider client={queryClient}>
      <SplitSelectedForceDialog units={units} forceName="Vanguard" gameId={1} playerId={1} onClose={vi.fn()} onSplit={vi.fn()} />
    </QueryClientProvider>,
  );
}

describe("SplitSelectedForceDialog", () => {
  beforeEach(() => {
    mockOrganisations({ getPlayerTemplates, getOrganisationTags, getOrganisationStructure });
    getSplitForceOptions.mockResolvedValue({
      unitInstanceId: 2,
      displayName: "Settler",
      leadershipModel: "Unled",
      healthyCount: 50,
      injuredCount: 0,
      totalStrength: 50,
      baseSize: 25,
    });
  });

  it("divides a lone unled unit into groups in a row", async () => {
    renderDialog([SETTLERS]);

    expect(await screen.findByRole("group", { name: /^Group 1 / })).toBeInTheDocument();
  });

  it.each([
    { force: "a lone commissioned unit", units: [PLATOON] },
    { force: "a Command", units: [PLATOON, SETTLERS] },
  ])("divides $force as a tree, under the Force's name", async ({ units }) => {
    renderDialog(units);

    expect(await screen.findByRole("group", { name: "Force 1" })).toBeInTheDocument();
    expect(screen.getByText("Split Force: Vanguard")).toBeInTheDocument();
  });

  it("says so when a unit's design is not among the player's own", async () => {
    renderDialog([PLATOON, { ...SETTLERS, unitTemplateId: 99 }]);

    expect(await screen.findByText("This force's organisation could not be loaded.")).toBeInTheDocument();
  });

  it("says so when the organisations cannot be read", async () => {
    getOrganisationTags.mockRejectedValue(new Error("offline"));
    renderDialog([PLATOON]);

    expect(await screen.findByText("This force's organisation could not be loaded.")).toBeInTheDocument();
  });
});
