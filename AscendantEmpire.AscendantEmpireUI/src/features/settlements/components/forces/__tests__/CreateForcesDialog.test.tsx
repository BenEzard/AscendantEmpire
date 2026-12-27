import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import { getOrganisationTags } from "@/features/game/advisors/military/militaryApi";
import { recruitCommand, recruitUnit } from "@/features/settlements/api/settlementUnitsApi";
import { getPlayerTemplates } from "@/features/unitdesign/api/templatesApi";

import CreateForcesDialog, { type CreateForcesMode } from "../CreateForcesDialog";
import { templateSummary } from "./unitTemplateFixtures";

vi.mock("@/features/settlements/api/settlementUnitsApi", () => ({ recruitCommand: vi.fn(), recruitUnit: vi.fn() }));
vi.mock("@/features/unitdesign/api/templatesApi", () => ({ getPlayerTemplates: vi.fn() }));

vi.mock("@/features/game/advisors/military/militaryApi", () => ({
  getOrganisationTags: vi.fn(async () => [
    { id: 1, code: "infantry", leadershipModel: "Commissioned" },
    { id: 2, code: "ranged", leadershipModel: "Commissioned" },
    { id: 3, code: "settler", leadershipModel: "Unled", unledBaseSize: 25, unledDefaultSize: 200, unledMaxSize: 200 },
    { id: 4, code: "militia", leadershipModel: "Commissioned" },
  ]),
  getOrganisationStructure: async (tagId: number) => ({
    movementDomain: "Land",
    maxTiers: tagId === 4 ? 1 : 3,
    rankTitles: ["Lieutenant", "Captain", "Major"],
    rankMaxSoldiers: [44, 220, 1000],
    tiers: [
      { tierIndex: 1, name: "Company", multiplier: tagId === 1 ? 10 : 5 },
      { tierIndex: 2, name: "Platoon", multiplier: 5 },
      { tierIndex: 3, name: "Battalion", multiplier: 2 },
    ],
  }),
}));

function renderDialog(mode: CreateForcesMode) {
  const onClose = vi.fn();
  const onUnitRecruited = vi.fn();

  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <CreateForcesDialog mode={mode} gameId={1} playerId={2} settlementId={7} onClose={onClose} onUnitRecruited={onUnitRecruited} />
    </QueryClientProvider>,
  );

  return { onClose, onUnitRecruited };
}

/** The button that takes the selected unit: recruiting it outright, or adding it to the Command. */
function confirmButton() {
  return screen.getByRole("button", { name: /^(Recruit|Add to Command)$/ });
}

/** Picks a unit and waits for its organisation, without which it cannot be recruited. */
async function selectUnit(name: string) {
  await userEvent.click(await screen.findByRole("button", { name }));
  await waitFor(() => expect(confirmButton()).toBeEnabled());
}

/** Moves the slider to the unit's nth size, counted from 0. */
function chooseSize(index: number) {
  fireEvent.change(screen.getByRole("slider", { name: "Troops" }), { target: { value: String(index) } });
}

describe("CreateForcesDialog", () => {
  beforeEach(() => {
    vi.mocked(recruitUnit).mockReset().mockResolvedValue(undefined);
    vi.mocked(recruitCommand).mockReset().mockResolvedValue(undefined);
    vi.mocked(getPlayerTemplates).mockResolvedValue([
      templateSummary(2, "Scout", { organisationTagCode: "scout" }),
      templateSummary(3, "Warrior"),
      templateSummary(4, "Spearman"),
      templateSummary(7, "Bowman", { organisationTagCode: "ranged" }),
      templateSummary(9, "Submarine", { movementDomain: "BelowWater" }),
      templateSummary(10, "Nomad", { organisationTagCode: null }),
      templateSummary(11, "Militiaman", { organisationTagCode: "militia" }),
    ]);
  });

  /** The usual case early in a game, when a slider that will not move needs explaining. */
  it("explains why a unit can only be recruited at one size, and only then", async () => {
    renderDialog("unit");

    await selectUnit("Militiaman");
    expect(screen.getByRole("slider", { name: "Troops" })).toBeDisabled();
    expect(screen.getByRole("img", { name: /^Larger forces need more tiers/ })).toBeInTheDocument();

    await selectUnit("Spearman");
    expect(screen.queryByRole("img", { name: /^Larger forces need more tiers/ })).not.toBeInTheDocument();
  });

  it("says the units are loading until they arrive", async () => {
    vi.mocked(getPlayerTemplates).mockReturnValue(new Promise(() => {}));
    renderDialog("unit");

    expect(screen.getByText("Loading your units…")).toBeInTheDocument();
  });

  it("says so when the player has no units to recruit, rather than blaming the filters", async () => {
    vi.mocked(getPlayerTemplates).mockResolvedValue([]);
    renderDialog("unit");

    expect(await screen.findByText("You have no units to recruit yet.")).toBeInTheDocument();
  });

  it("says so when the units could not be loaded", async () => {
    vi.mocked(getPlayerTemplates).mockRejectedValue(new Error("Offline"));
    renderDialog("unit");

    expect(await screen.findByText("Your units could not be loaded.")).toBeInTheDocument();
  });

  it("narrows the grid to the chosen domain", async () => {
    renderDialog("unit");

    await userEvent.click(screen.getByRole("radio", { name: "Below Water" }));

    expect(await screen.findByRole("button", { name: "Submarine" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Spearman" })).not.toBeInTheDocument();
  });

  /** The dialog stops key presses at its own edge, which must not cost the search field its typing. */
  it("narrows the grid to names containing the search text, whatever its case", async () => {
    renderDialog("unit");

    await userEvent.type(screen.getByRole("searchbox", { name: "Search units" }), "SPEAR");

    expect(await screen.findByRole("button", { name: "Spearman" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Scout" })).not.toBeInTheDocument();
  });

  /** A size chosen for one unit may not be legal for the next. */
  it("starts the size again when another unit is picked", async () => {
    renderDialog("unit");

    await selectUnit("Spearman");
    chooseSize(1);
    expect(screen.getByRole("slider", { name: "Troops" })).toHaveValue("1");

    await selectUnit("Bowman");
    expect(screen.getByRole("slider", { name: "Troops" })).toHaveValue("0");
  });

  it.each([
    { unit: "Scout", why: "its organisation is not one the server knows" },
    { unit: "Nomad", why: "it carries no organisation" },
  ])("says so when the unit cannot be sized because $why", async ({ unit }) => {
    renderDialog("unit");

    await userEvent.click(await screen.findByRole("button", { name: unit }));

    expect(await screen.findByText("This unit has no military organisation.")).toBeInTheDocument();
    expect(confirmButton()).toBeDisabled();
  });

  it("recruits the selected Unit in the settlement, says so and closes", async () => {
    const { onClose, onUnitRecruited } = renderDialog("unit");

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(confirmButton());

    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
    expect(recruitUnit).toHaveBeenCalledExactlyOnceWith(7, { unitTemplateId: 4, troops: 50 });
    expect(onUnitRecruited).toHaveBeenCalledExactlyOnceWith("Spearman recruited with 50 troops.");
  });

  /** The player keeps their choices, so they can fix what was refused and try again. */
  it("stays open and gives the server's reason when the Unit is refused", async () => {
    vi.mocked(recruitUnit).mockRejectedValue(new Error("It is not your turn."));
    const { onClose, onUnitRecruited } = renderDialog("unit");

    await selectUnit("Spearman");
    await userEvent.click(confirmButton());

    expect(await screen.findByText("It is not your turn.")).toBeInTheDocument();
    expect(confirmButton()).toBeEnabled();
    expect(onUnitRecruited).not.toHaveBeenCalled();
    expect(onClose).not.toHaveBeenCalled();
  });

  /** Otherwise a second click would recruit a second Unit. */
  it("cannot recruit again while the first is being sent, even once another unit is picked", async () => {
    let finishRecruiting = () => {};
    vi.mocked(recruitUnit).mockReturnValue(new Promise((resolve) => (finishRecruiting = resolve)));
    const { onClose } = renderDialog("unit");

    await selectUnit("Spearman");
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Bowman" }));
    expect(confirmButton()).toBeDisabled();

    finishRecruiting();
    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
  });

  it("recruits every Force added to the Command together, says so and closes", async () => {
    const { onClose, onUnitRecruited } = renderDialog("command");
    expect(screen.getByRole("button", { name: "Recruit Command" })).toBeDisabled();

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await selectUnit("Bowman");
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruit Command" }));

    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
    expect(recruitCommand).toHaveBeenCalledExactlyOnceWith(7, [
      { unitTemplateId: 4, troops: 50 },
      { unitTemplateId: 7, troops: 5 },
    ]);
    expect(onUnitRecruited).toHaveBeenCalledExactlyOnceWith("Command recruited with 2 units and 55 troops.");
  });

  /** The player may have spent a while building it, so a refusal must not cost them the Command. */
  it("keeps the Command and gives the server's reason when it is refused", async () => {
    vi.mocked(recruitCommand).mockRejectedValue(new Error("It is not your turn."));
    const { onClose } = renderDialog("command");

    await selectUnit("Spearman");
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruit Command" }));

    expect(await screen.findByText("It is not your turn.")).toBeInTheDocument();
    expect(within(screen.getByRole("list", { name: "Forces in this Command" })).getAllByRole("listitem")).toHaveLength(1);
    expect(screen.getByRole("button", { name: "Recruit Command" })).toBeEnabled();
    expect(onClose).not.toHaveBeenCalled();
  });

  /** The refusal may name a Force that is no longer in the Command. */
  it.each(["adding", "removing"])("clears a refusal on %s a Force", async (change) => {
    vi.mocked(recruitCommand).mockRejectedValue(new Error("It is not your turn."));
    renderDialog("command");

    await selectUnit("Spearman");
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruit Command" }));
    expect(await screen.findByText("It is not your turn.")).toBeInTheDocument();

    if (change === "adding") {
      await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
      await userEvent.click(confirmButton());
    } else {
      await userEvent.click(screen.getByRole("button", { name: "Remove Spearman Company" }));
    }

    await waitFor(() => expect(screen.queryByText("It is not your turn.")).not.toBeInTheDocument());
  });

  /** The server recruits what it was sent, whatever is changed here afterwards. */
  it("cannot be changed or discarded while the Command is being sent", async () => {
    let finishRecruiting = () => {};
    vi.mocked(recruitCommand).mockReturnValue(new Promise((resolve) => (finishRecruiting = resolve)));
    const { onClose } = renderDialog("command");

    await selectUnit("Spearman");
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruit Command" }));

    expect(screen.getByRole("button", { name: "Remove Spearman Company" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Cancel" })).toBeDisabled();
    await userEvent.keyboard("{Escape}");
    expect(screen.queryByText("Discard Command")).not.toBeInTheDocument();
    expect(onClose).not.toHaveBeenCalled();

    finishRecruiting();
    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
  });

  /** A Command still has its hierarchy to settle, so nothing is sent yet. */
  it("draws the Force in Hierarchy under its officers, staying open, when added to a Command", async () => {
    const { onClose } = renderDialog("command");

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(confirmButton());

    const tree = within(screen.getByRole("list", { name: "Command hierarchy" }));
    expect(tree.getByText("Spearman Platoon")).toBeInTheDocument();
    expect(tree.getAllByRole("img", { name: "Lieutenant" })).toHaveLength(5);
    expect(tree.getAllByRole("img", { name: "Captain" })).toHaveLength(1);
    expect(tree.getAllByRole("img", { name: "Major" })).toHaveLength(1);
    expect(screen.getByRole("button", { name: "Recruitment Options" })).toHaveAttribute("aria-expanded", "false");
    expect(recruitCommand).not.toHaveBeenCalled();
    expect(onClose).not.toHaveBeenCalled();
  });

  /** Folding Hierarchy away unmounts the tree, which must not reopen what the player closed. */
  it("collapses a branch into one placeholder, which outlasts a visit to Recruitment Options, and expands it again", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(confirmButton());
    expect(screen.getAllByText("Company")).toHaveLength(5);

    await userEvent.click(screen.getByRole("button", { name: "Spearman Platoon branch" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(screen.getByRole("button", { name: "Hierarchy" }));

    expect(screen.getByText("5 Companies")).toBeInTheDocument();
    expect(screen.queryByText("Company")).not.toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Spearman Platoon branch" }));

    expect(screen.getAllByText("Company")).toHaveLength(5);
  });

  it("collapses and expands a whole level at once", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    chooseSize(2);
    await userEvent.click(confirmButton());

    // Level 3 starts collapsed.
    expect(screen.getAllByText("5 Companies")).toHaveLength(2);

    await userEvent.click(screen.getByRole("button", { name: "Collapse Level 2" }));

    expect(screen.getByText("2 Platoons")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Expand Level 3" })).toBeDisabled();

    await userEvent.click(screen.getByRole("button", { name: "Expand Level 2" }));
    await userEvent.click(screen.getByRole("button", { name: "Expand Level 3" }));

    expect(screen.getAllByText("Company")).toHaveLength(10);
  });

  it("keeps a level collapsed for a Force added later", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Collapse Level 2" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(confirmButton());

    expect(screen.getAllByText("5 Companies")).toHaveLength(2);
    expect(screen.getByRole("button", { name: "Expand Level 2" })).toBeEnabled();
  });

  /** A Command is built from several units, so filtering afresh for each would be tedious. */
  it("keeps the filters after a Recruit", async () => {
    renderDialog("command");

    await userEvent.click(screen.getByRole("radio", { name: "Land" }));
    await userEvent.type(screen.getByRole("searchbox", { name: "Search units" }), "spear");
    await selectUnit("Spearman");
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));

    expect(screen.getByRole("searchbox", { name: "Search units" })).toHaveValue("spear");
    expect(screen.getByRole("radio", { name: "Land" })).toBeChecked();
  });

  /** Escape in the question answers the question; it must not also close the dialog behind it. */
  it("asks before discarding a Command with Forces in it", async () => {
    const { onClose } = renderDialog("command");

    await selectUnit("Spearman");
    await userEvent.click(confirmButton());
    await userEvent.keyboard("{Escape}");
    expect(screen.getByText("Discard Command")).toBeInTheDocument();

    await userEvent.keyboard("{Escape}");
    expect(screen.queryByText("Discard Command")).not.toBeInTheDocument();
    expect(onClose).not.toHaveBeenCalled();

    await userEvent.click(screen.getByRole("button", { name: "Cancel" }));
    await userEvent.click(screen.getByRole("button", { name: "Discard" }));
    expect(onClose).toHaveBeenCalledTimes(1);
  });

  it("says the organisation is loading while a selected unit waits on it", async () => {
    vi.mocked(getOrganisationTags).mockReturnValueOnce(new Promise(() => {}));
    renderDialog("unit");

    await userEvent.click(await screen.findByRole("button", { name: "Spearman" }));

    expect(screen.getByText("Loading your military organisation…")).toBeInTheDocument();
  });

  /** The footer stays put as Hierarchy opens, so a double click would otherwise recruit the same Force twice. */
  it("cannot recruit again until the player leaves Hierarchy", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    await userEvent.click(confirmButton());
    expect(confirmButton()).toBeDisabled();

    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    expect(confirmButton()).toBeEnabled();
  });

  /** Selecting the same unit twice means two Forces, not one replaced or topped up. */
  it("adds another Force to Hierarchy with each Recruit", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await selectUnit("Bowman");
    await userEvent.click(confirmButton());

    const tree = within(screen.getByRole("list", { name: "Command hierarchy" }));
    expect(tree.getAllByText("Spearman Company")).toHaveLength(2);
    expect(tree.getAllByText("Bowman Company")).toHaveLength(1);
  });

  it("lists the Forces above the tree in the order they were added", async () => {
    renderDialog("command");

    for (const name of ["Spearman", "Bowman", "Warrior"]) {
      await selectUnit(name);
      await userEvent.click(confirmButton());
      await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    }

    await userEvent.click(screen.getByRole("button", { name: "Hierarchy" }));

    const cards = within(screen.getByRole("list", { name: "Forces in this Command" })).getAllByRole("listitem");
    expect(cards.map((card) => card.textContent)).toEqual(["Spearman Company10", "Bowman Company5", "Warrior Company10"]);
  });

  /** The two are alike but for their branches, so a mix-up over which went would show as the wrong one being collapsed. */
  it("removes only the Force whose card was used, leaving the others' branches as they were", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getAllByRole("button", { name: "Spearman Platoon branch" })[1]);

    await userEvent.click(screen.getAllByRole("button", { name: "Remove Spearman Platoon" })[0]);

    expect(within(screen.getByRole("list", { name: "Forces in this Command" })).getAllByRole("listitem")).toHaveLength(1);
    expect(screen.getByText("5 Companies")).toBeInTheDocument();
    expect(screen.queryByText("Company")).not.toBeInTheDocument();
  });

  /** The button goes with its card; were focus lost with it, Escape would close the Settlement Manager beneath as well. */
  it("still answers Escape itself after the last Force is removed", async () => {
    const { onClose } = renderDialog("command");
    const onWindowKeyDown = vi.fn();

    await selectUnit("Spearman");
    await userEvent.click(confirmButton());
    await userEvent.click(screen.getByRole("button", { name: "Remove Spearman Company" }));
    window.addEventListener("keydown", onWindowKeyDown);
    await userEvent.keyboard("{Escape}");
    window.removeEventListener("keydown", onWindowKeyDown);

    expect(screen.getByText(/^Select a unit in Recruitment Options/)).toBeInTheDocument();
    expect(onClose).toHaveBeenCalledTimes(1);
    expect(onWindowKeyDown).not.toHaveBeenCalled();
  });

  /** Folding Recruitment Options unmounts it, so a selection held inside it would be lost on a visit to Hierarchy. */
  it("describes the selected unit, and still does after a visit to Hierarchy", async () => {
    renderDialog("command");

    await userEvent.click(await screen.findByRole("button", { name: "Spearman" }));
    expect(within(screen.getByRole("complementary", { name: "Unit information" })).getByRole("heading", { name: "Spearman" })).toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Hierarchy" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));

    expect(within(screen.getByRole("complementary", { name: "Unit information" })).getByRole("heading", { name: "Spearman" })).toBeInTheDocument();
  });
});
